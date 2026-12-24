using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Plans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;

namespace ExpenseTracker.Api;

/// <summary>Routes for an organization's plan, for the card company's messages, and for the app's owner.</summary>
public static class PlanEndpoints
{
    // Far more than PayHere sends.
    private const int MaxMessageBytes = 32 * 1024;

    /// <summary>Maps the routes.</summary>
    public static void MapPlanEndpoints(this IEndpointRouteBuilder app)
    {
        var owner = new AuthorizeAttribute { Roles = AuthEndpoints.OwnerRole };
        var plan = app.MapGroup("/api/plan").OrganizationsOnly().RequireAuthorization(owner);
        plan.MapGet("", async (PlanService s, CurrentOrganization o, IStore<AppUser> users, CancellationToken ct) => await s.GetAsync(o.Info, (await users.ListAsync(ct)).Count, ct));
        plan.MapPost("/next", async (NextPlanRequest r, PlanService s, CurrentOrganization o, CancellationToken ct) => { await s.GoToAsync(o.Info.Id, r.PlanId, ct); return Results.NoContent(); });
        plan.MapPost("/slips", async (HttpRequest http, PlanService s, CurrentOrganization o, CurrentMember member, CancellationToken ct) =>
        {
            var form = await http.ReadFormAsync(ct);
            var file = await BillEndpoints.ReadFileAsync(form.Files["file"], ct) ?? throw new DomainException("Choose the slip.");
            await s.SendSlipAsync(o.Info.Id, int.TryParse(form["planId"], out var id) ? id : 0, form["isYearly"] == "true", file, member.RequireName(), ct);
            return Results.NoContent();
        });
        plan.MapDelete("/slips/{id:int}", async (int id, PlanService s, CurrentOrganization o, CancellationToken ct) => Done(await s.CancelSlipAsync(o.Info.Id, id, ct)));
        plan.MapGet("/slips/{id:int}", async (int id, HttpContext http, PlanService s, CurrentOrganization o, CancellationToken ct) => Slip(http, await s.SlipAsync(id, o.Info.Id, ct)));
        plan.MapPost("/card", async (CardPaymentRequest r, PlanService s, CurrentOrganization o, CurrentMember member, CancellationToken ct) => await s.StartCardAsync(o.Info.Id, r, member.RequireName(), ct));

        // Nobody is signed in here; the signature shows who it is from.
        app.MapPost("/api/payments/payhere", async (HttpRequest http, PlanService s, CancellationToken ct) =>
        {
            if (!http.HasFormContentType) return Results.BadRequest();
            if (http.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size) size.MaxRequestBodySize = MaxMessageBytes;
            var form = await http.ReadFormAsync(ct);
            return await s.HandleAsync(form.ToDictionary(f => f.Key, f => f.Value.ToString()), ct) ? Results.Ok() : Results.BadRequest();
        });

        var admin = app.MapGroup("/api/admin").AppOwnerOnly().RequireAuthorization(owner);
        admin.MapGet("", (PlanService s, CancellationToken ct) => s.AdminAsync(ct));
        admin.MapGet("/waiting", async (PlanService s, CancellationToken ct) => new { waiting = await s.WaitingAsync(ct) });
        admin.MapPut("/plans/{id:int}", async (int id, SavePlanRequest r, PlanService s, CancellationToken ct) => Done(await s.SavePlanAsync(id, r, ct)));
        admin.MapPut("/bank-details", async (SaveBankDetailsRequest r, PlanService s, CancellationToken ct) => { await s.SaveBankDetailsAsync(r.BankDetails, ct); return Results.NoContent(); });
        admin.MapGet("/payments/{id:int}/slip", async (int id, HttpContext http, PlanService s, CancellationToken ct) => Slip(http, await s.SlipAsync(id, null, ct)));
        admin.MapPost("/payments/{id:int}/approve", async (int id, PlanService s, CancellationToken ct) => Done(await s.ApproveSlipAsync(id, ct)));
        admin.MapPost("/payments/{id:int}/refuse", async (int id, ReasonRequest r, PlanService s, CancellationToken ct) => Done(await s.RefuseSlipAsync(id, r.Reason, ct)));
    }

    // Together with the owner role this leaves only whoever set up the server.
    private static RouteGroupBuilder AppOwnerOnly(this RouteGroupBuilder group) => group.AddEndpointFilter(async (context, next) =>
        context.HttpContext.RequestServices.GetRequiredService<CurrentOrganization>().Info.IsFirst ? await next(context) : Results.Problem(detail: "Only the owner of this app can do this.", statusCode: StatusCodes.Status403Forbidden));

    private static IResult Slip(HttpContext http, PlanSlip? slip)
    {
        if (slip is null) return Results.NotFound();
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(slip.Data, slip.ContentType);
    }

    private static IResult Done(bool found) => found ? Results.NoContent() : Results.NotFound();
}
