using System.Text;
using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;
using Microsoft.AspNetCore.Authorization;

namespace ExpenseTracker.Api;

/// <summary>Routes for an organization's petty cash. The service checks who holds a box; these check the rest.</summary>
public static class PettyCashEndpoints
{
    /// <summary>Maps the routes under a protected group.</summary>
    public static void MapPettyCashEndpoints(this IEndpointRouteBuilder api)
    {
        var owner = new AuthorizeAttribute { Roles = AuthEndpoints.OwnerRole };
        var cash = api.MapArea(AppArea.Expenses).OrganizationsOnly().NeedsPart(OrganizationPart.PettyCash).MapGroup("/cash");
        cash.MapGet("", (PettyCashService s, CancellationToken ct) => s.GetAsync(ct));
        cash.MapGet("/options", (PettyCashService s, CancellationToken ct) => s.OptionsAsync(ct));

        cash.MapPost("/boxes", async (SaveCashBoxRequest r, PettyCashService s, CancellationToken ct) => Results.Ok(new { id = await s.AddBoxAsync(r, ct) })).RequireAuthorization(owner);
        cash.MapPut("/boxes/{id:int}", async (int id, SaveCashBoxRequest r, PettyCashService s, CancellationToken ct) => Done(await s.ChangeBoxAsync(id, r, ct))).RequireAuthorization(owner);
        cash.MapDelete("/boxes/{id:int}", async (int id, PettyCashService s, CancellationToken ct) => Done(await s.RemoveBoxAsync(id, ct))).RequireAuthorization(owner);
        cash.MapPost("/boxes/{id:int}/close", async (int id, PettyCashService s, CancellationToken ct) => Done(await s.CloseBoxAsync(id, ct))).RequireAuthorization(owner);
        cash.MapPost("/boxes/{id:int}/reopen", async (int id, PettyCashService s, CancellationToken ct) => Done(await s.ReopenBoxAsync(id, ct))).RequireAuthorization(owner);
        cash.MapPost("/boxes/{id:int}/handover", async (int id, HandoverRequest r, PettyCashService s, CancellationToken ct) => Done(await s.StartHandoverAsync(id, r, ct))).RequireAuthorization(owner);
        cash.MapDelete("/boxes/{id:int}/handover", async (int id, PettyCashService s, CancellationToken ct) => Done(await s.CancelHandoverAsync(id, ct))).RequireAuthorization(owner);
        cash.MapPost("/boxes/{id:int}/handover/confirm", async (int id, ConfirmHandoverRequest r, PettyCashService s, CancellationToken ct) => Done(await s.ConfirmHandoverAsync(id, r, ct)));

        cash.MapPost("/boxes/{id:int}/money", async (int id, CashMoneyRequest r, PettyCashService s, CancellationToken ct) => Done(await s.MoveMoneyAsync(id, r, ct)));
        cash.MapPost("/boxes/{id:int}/transfer", async (int id, CashTransferRequest r, PettyCashService s, CancellationToken ct) => Done(await s.TransferAsync(id, r, ct)));
        cash.MapPost("/boxes/{id:int}/count", async (int id, CashCountRequest r, PettyCashService s, CancellationToken ct) => Done(await s.CountAsync(id, r, ct)));
        cash.MapPost("/movements/{id:int}/reverse", async (int id, ReasonRequest r, PettyCashService s, CancellationToken ct) => Done(await s.ReverseAsync(id, r.Reason, ct)));
        cash.MapPost("/advances/{id:int}/settle", async (int id, SettleAdvanceRequest r, PettyCashService s, CancellationToken ct) => Done(await s.SettleAdvanceAsync(id, r, ct)));
        cash.MapPost("/advances/{id:int}/reopen", async (int id, ReasonRequest r, PettyCashService s, CancellationToken ct) => Done(await s.ReopenAdvanceAsync(id, r.Reason, ct)));
        cash.MapPost("/pay-back", async (PayBackRequest r, PettyCashService s, CancellationToken ct) => { await s.PayBackAsync(r, ct); return Results.NoContent(); });
        cash.MapPost("/boxes/{id:int}/top-up-requests", async (int id, AskTopUpRequest r, PettyCashService s, CancellationToken ct) => Done(await s.AskTopUpAsync(id, r, ct)));
        cash.MapDelete("/top-up-requests/{id:int}", async (int id, PettyCashService s, CancellationToken ct) => Done(await s.RefuseTopUpAsync(id, null, cancel: true, ct)));

        cash.MapGet("/boxes/{id:int}/report", async (int id, DateOnly? from, DateOnly? to, PettyCashService s, CancellationToken ct) => await s.ReportAsync(id, from, to, ct) is { } report ? Results.Ok(report) : Results.NotFound());
        cash.MapGet("/boxes/{id:int}/report/export", async (int id, DateOnly? from, DateOnly? to, PettyCashService s, CancellationToken ct) =>
            await s.ReportCsvAsync(id, from, to, ct) is { } csv ? CsvFile(csv, $"petty-cash-{from?.ToString("yyyy-MM-dd") ?? "start"}-to-{to?.ToString("yyyy-MM-dd") ?? "now"}.csv") : Results.NotFound()).Needs(Feature.ExportBills);

        // Deciding needs the role, not edit access.
        var approvals = api.MapGroup("/cash").OrganizationsOnly().NeedsPart(OrganizationPart.PettyCash).ApproversOnly();
        approvals.MapPost("/top-up-requests/{id:int}/accept", async (int id, PettyCashService s, CancellationToken ct) => Done(await s.AcceptTopUpAsync(id, ct)));
        approvals.MapPost("/top-up-requests/{id:int}/refuse", async (int id, ReasonRequest r, PettyCashService s, CancellationToken ct) => Done(await s.RefuseTopUpAsync(id, r.Reason, cancel: false, ct)));
        // An approver may only be able to view expenses, and still has to be able to give a large advance.
        api.MapGroup("").OrganizationsOnly().NeedsPart(OrganizationPart.PettyCash).MapPost("/cash/boxes/{id:int}/advances", async (int id, AdvanceRequest r, PettyCashService s, CancellationToken ct) => Done(await s.GiveAdvanceAsync(id, r, ct)))
            .AddEndpointFilter(async (context, next) =>
            {
                var services = context.HttpContext.RequestServices;
                var member = services.GetRequiredService<CurrentMember>();
                return member.CanApprove || (await services.GetRequiredService<AuthService>().FindAsync(member.Id ?? 0, context.HttpContext.RequestAborted))?.Access.Expenses == AccessLevel.Edit
                    ? await next(context) : Results.Problem(detail: "You can view this but not change it. Ask the owner.", statusCode: StatusCodes.Status403Forbidden);
            });
    }

    /// <summary>A CSV file that Excel reads correctly in any language.</summary>
    public static IResult CsvFile(string csv, string name) =>
        // A byte order mark lets Excel read Sinhala text correctly.
        Results.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv; charset=utf-8", name);

    private static IResult Done(bool found) => found ? Results.NoContent() : Results.NotFound();
}
