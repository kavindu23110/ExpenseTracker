using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;
using Microsoft.AspNetCore.Authorization;

namespace ExpenseTracker.Api;

/// <summary>Routes only registered organizations have: their settings, approvals, bin and bill history.</summary>
public static class OrganizationEndpoints
{
    /// <summary>Maps the routes under a protected group.</summary>
    public static void MapOrganizationEndpoints(this IEndpointRouteBuilder api)
    {
        var owner = new AuthorizeAttribute { Roles = AuthEndpoints.OwnerRole };
        var settings = api.MapGroup("/organization").OrganizationsOnly();
        settings.MapGet("/settings", (OrganizationRecords s, CancellationToken ct) => s.GetAsync(ct));
        settings.MapPut("/settings", async (SaveOrganizationSettingsRequest r, OrganizationRecords s, CancellationToken ct) => { await s.SaveAsync(r, ct); return Results.NoContent(); }).RequireAuthorization(owner);
        settings.MapPut("/parts", async (SetPartsRequest r, OrganizationRecords s, CancellationToken ct) => { await s.SetPartsAsync(r, ct); return Results.NoContent(); }).RequireAuthorization(owner);
        settings.MapPut("/members/{id:int}/role", async (int id, SetRoleRequest r, AuthService s, CancellationToken ct) => Done(await s.ChangeRoleAsync(id, r.Role, ct))).RequireAuthorization(owner);

        var bills = api.MapArea(AppArea.Expenses).OrganizationsOnly();
        bills.MapGet("/bills/{id:int}/history", async (int id, BillReviewService s, CancellationToken ct) => await s.HistoryAsync(id, ct) is { } history ? Results.Ok(history) : Results.NotFound());

        bills.MapPost("/bills/{id:int}/refunds", async (int id, RefundRequest r, IBillFilingService s, CancellationToken ct) => Done(await s.RefundAsync(id, r, ct)));

        // Deciding needs the role, not edit access.
        var approvals = api.MapGroup("").OrganizationsOnly().ApproversOnly();
        approvals.MapGet("/bills/waiting", (BillReviewService s, CancellationToken ct) => s.WaitingAsync(ct));
        approvals.MapPost("/bills/{id:int}/approve", async (int id, ApproveBillRequest r, BillReviewService s, CancellationToken ct) => Done(await s.ApproveAsync(id, r.Amount, ct)));
        approvals.MapPost("/bills/{id:int}/reject", async (int id, RejectBillRequest r, BillReviewService s, CancellationToken ct) => Done(await s.RejectAsync(id, r.Reason, ct)));

        var bin = api.MapGroup("/bin").OrganizationsOnly().RequireAuthorization(owner);
        bin.MapGet("", (BillReviewService s, CancellationToken ct) => s.BinAsync(ct));
        bin.MapPost("/{id:int}/restore", async (int id, BillReviewService s, CancellationToken ct) => Done(await s.RestoreAsync(id, ct)));
        bin.MapDelete("/{id:int}", async (int id, BillReviewService s, CancellationToken ct) => Done(await s.EraseAsync(id, ct)));
    }

    /// <summary>Closes routes to the household.</summary>
    public static RouteGroupBuilder OrganizationsOnly(this RouteGroupBuilder group) => group.AddEndpointFilter(async (context, next) =>
        context.HttpContext.RequestServices.GetRequiredService<OrganizationRecords>().Available ? await next(context) : Refused("Only registered organizations have this."));

    /// <summary>Closes routes while a part is turned off. One outside the plan can still be viewed.</summary>
    public static RouteGroupBuilder NeedsPart(this RouteGroupBuilder group, OrganizationPart part) => group.AddEndpointFilter(async (context, next) =>
        await context.HttpContext.RequestServices.GetRequiredService<OrganizationRecords>().WhyNotAsync(part, HttpMethods.IsGet(context.HttpContext.Request.Method), context.HttpContext.RequestAborted) is { } reason ? Refused(reason) : await next(context));

    /// <summary>Closes routes to everyone but the owner and approvers.</summary>
    public static RouteGroupBuilder ApproversOnly(this RouteGroupBuilder group) => group.AddEndpointFilter(async (context, next) =>
        context.HttpContext.RequestServices.GetRequiredService<CurrentMember>().CanApprove ? await next(context) : Refused("Only the owner and approvers can do this."));

    /// <summary>Closes routes to everyone but the owner, approvers and accountants.</summary>
    public static RouteGroupBuilder BankViewersOnly(this RouteGroupBuilder group) => group.AddEndpointFilter(async (context, next) =>
        context.HttpContext.RequestServices.GetRequiredService<CurrentMember>().SeesBank ? await next(context) : Refused("Only the owner, approvers and accountants can see this."));

    private static IResult Refused(string detail) => Results.Problem(detail: detail, statusCode: StatusCodes.Status403Forbidden);

    private static IResult Done(bool found) => found ? Results.NoContent() : Results.NotFound();
}

/// <summary>Sends news about approvals in the background.</summary>
public sealed class ApprovalWorker(ApprovalNotices notices, OrganizationScopes scopes, ILogger<ApprovalWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var notice in notices.ReadAsync(stoppingToken))
        {
            try
            {
                await scopes.RunAsync(notice.Organization, s => s.GetRequiredService<ApprovalNoticeService>().SendAsync(notice, stoppingToken));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "News about an approval could not be sent.");
            }
        }
    }
}
