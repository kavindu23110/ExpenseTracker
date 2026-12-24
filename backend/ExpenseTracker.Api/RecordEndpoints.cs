using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;
using Microsoft.AspNetCore.Authorization;

namespace ExpenseTracker.Api;

/// <summary>Routes for an organization's supplier bills, projects, suppliers, account codes, files, subscriptions and reports.</summary>
public static class RecordEndpoints
{
    /// <summary>Maps the routes under a protected group.</summary>
    public static void MapRecordEndpoints(this IEndpointRouteBuilder api)
    {
        var owner = new AuthorizeAttribute { Roles = AuthEndpoints.OwnerRole };
        RouteGroupBuilder Part(OrganizationPart part) => api.MapArea(AppArea.Expenses).OrganizationsOnly().NeedsPart(part);

        var everyone = api.MapArea(AppArea.Expenses).OrganizationsOnly();
        everyone.MapGet("/bills/same-invoice", (string? shop, string? billNo, int? except, SupplierBillService s, CancellationToken ct) => s.SameInvoiceAsync(shop, billNo, except, ct));
        everyone.MapGet("/projects", (RecordListService s, CancellationToken ct) => s.ProjectsAsync(ct));
        // Files stay readable when their part is turned off.
        everyone.MapGet("/files/{id:int}", async (int id, HttpContext http, SupplierBillService s, CancellationToken ct) =>
        {
            if (await s.FileAsync(id, ct) is not { } file) return Results.NotFound();
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(file.Data, file.ContentType);
        });
        everyone.MapGet("/reports", (ReportService s, CancellationToken ct) => s.KindsAsync(ct));
        everyone.MapGet("/reports/{kind}", async (string kind, DateOnly? from, DateOnly? to, string? shop, ReportService s, CancellationToken ct) => await s.GetAsync(kind, from, to, shop, ct) is { } report ? Results.Ok(report) : Results.NotFound());
        api.MapArea(AppArea.Expenses).Needs(Feature.ExportBills).OrganizationsOnly().MapGet("/reports/{kind}/export", async (string kind, DateOnly? from, DateOnly? to, string? shop, ReportService s, CancellationToken ct) =>
            await s.CsvAsync(kind, from, to, shop, ct) is { } csv ? PettyCashEndpoints.CsvFile(csv, $"{kind}-{from?.ToString("yyyy-MM-dd") ?? "start"}-to-{to?.ToString("yyyy-MM-dd") ?? "now"}.csv") : Results.NotFound());

        var suppliers = Part(OrganizationPart.SupplierBills);
        suppliers.MapGet("/unpaid", (SupplierBillService s, CancellationToken ct) => s.UnpaidAsync(ct));
        suppliers.MapPost("/bills/{id:int}/payments", async (int id, PayBillAmountRequest r, SupplierBillService s, CancellationToken ct) => Done(await s.PayAsync(id, r, ct)));
        suppliers.MapDelete("/bills/{id:int}/payments/{payment:int}", async (int id, int payment, SupplierBillService s, CancellationToken ct) => Done(await s.RemovePaymentAsync(id, payment, ct)));
        suppliers.MapPost("/bills/{id:int}/credits", async (int id, CreditNoteRequest r, SupplierBillService s, CancellationToken ct) => Done(await s.CreditAsync(id, r, ct)));

        var projects = Part(OrganizationPart.Projects);
        projects.MapPost("/projects", async (SaveProjectRequest r, RecordListService s, CancellationToken ct) => Results.Ok(new { id = await s.AddProjectAsync(r, ct) })).RequireAuthorization(owner);
        projects.MapPut("/projects/{id:int}", async (int id, SaveProjectRequest r, RecordListService s, CancellationToken ct) => Done(await s.ChangeProjectAsync(id, r, ct))).RequireAuthorization(owner);
        projects.MapDelete("/projects/{id:int}", async (int id, RecordListService s, CancellationToken ct) => Done(await s.RemoveProjectAsync(id, ct))).RequireAuthorization(owner);

        var details = Part(OrganizationPart.TaxAndSuppliers);
        details.MapGet("/suppliers", (RecordListService s, CancellationToken ct) => s.SuppliersAsync(ct));
        details.MapPut("/suppliers", async (SaveSupplierRequest r, RecordListService s, CancellationToken ct) => { await s.SaveSupplierAsync(r, ct); return Results.NoContent(); });

        var accounts = Part(OrganizationPart.AccountCodes);
        accounts.MapGet("/accounts", (RecordListService s, CancellationToken ct) => s.AccountsAsync(ct));
        accounts.MapPut("/accounts", async (SaveAccountsRequest r, RecordListService s, CancellationToken ct) => { await s.SaveAccountsAsync(r, ct); return Results.NoContent(); }).RequireAuthorization(owner);

        var files = Part(OrganizationPart.NotesAndFiles);
        files.MapPost("/bills/{id:int}/files", async (int id, HttpRequest http, SupplierBillService s, CancellationToken ct) => Done(await s.AddFileAsync(id, null, await ReadAsync(http, ct), ct)));
        files.MapDelete("/files/{id:int}", async (int id, SupplierBillService s, CancellationToken ct) => Done(await s.RemoveFileAsync(id, ofBill: true, ct)));

        var subscriptions = Part(OrganizationPart.Subscriptions).MapGroup("/subscriptions");
        subscriptions.MapGet("", (SubscriptionService s, CancellationToken ct) => s.GetAsync(ct));
        subscriptions.MapPost("", async (SaveSubscriptionRequest r, SubscriptionService s, CancellationToken ct) => Results.Ok(new { id = await s.AddAsync(r, ct) }));
        subscriptions.MapPut("/{id:int}", async (int id, SaveSubscriptionRequest r, SubscriptionService s, CancellationToken ct) => Done(await s.ChangeAsync(id, r, ct)));
        subscriptions.MapPost("/{id:int}/cancel", async (int id, SubscriptionService s, CancellationToken ct) => Done(await s.SetCancelledAsync(id, true, ct)));
        subscriptions.MapPost("/{id:int}/resume", async (int id, SubscriptionService s, CancellationToken ct) => Done(await s.SetCancelledAsync(id, false, ct)));
        subscriptions.MapDelete("/{id:int}", async (int id, SubscriptionService s, CancellationToken ct) => Done(await s.RemoveAsync(id, ct)));
        subscriptions.MapPost("/{id:int}/files", async (int id, HttpRequest http, SupplierBillService s, CancellationToken ct) => Done(await s.AddFileAsync(null, id, await ReadAsync(http, ct), ct)));
        subscriptions.MapDelete("/files/{id:int}", async (int id, SupplierBillService s, CancellationToken ct) => Done(await s.RemoveFileAsync(id, ofBill: false, ct)));
    }

    /// <summary>Maps the routes for bank statements and closing months.</summary>
    public static void MapClosingEndpoints(this IEndpointRouteBuilder api)
    {
        var bank = api.MapArea(AppArea.Expenses).OrganizationsOnly().NeedsPart(OrganizationPart.BankMatching).BankViewersOnly().MapGroup("/bank");
        bank.MapGet("", (BankService s, CancellationToken ct) => s.GetAsync(ct));
        bank.MapPost("/lines", (UploadBankLinesRequest r, BankService s, CancellationToken ct) => s.UploadAsync(r, ct));
        bank.MapDelete("/uploads/{no:int}", async (int no, BankService s, CancellationToken ct) => Done(await s.RemoveUploadAsync(no, ct)));
        bank.MapPost("/lines/{id:int}/match", async (int id, MatchBankLineRequest r, BankService s, CancellationToken ct) => Done(await s.MatchAsync(id, r, ct)));
        bank.MapPost("/lines/{id:int}/ignore", async (int id, ReasonRequest r, BankService s, CancellationToken ct) => Done(await s.IgnoreAsync(id, r.Reason, ct)));
        bank.MapPost("/lines/{id:int}/clear", async (int id, BankService s, CancellationToken ct) => Done(await s.ClearAsync(id, ct)));
        bank.MapPost("/lines/{id:int}/bill", async (int id, BillFromBankLineRequest r, BankService s, CancellationToken ct) => await s.AddBillAsync(id, r, ct) is { } bill ? Results.Ok(new { id = bill }) : Results.NotFound());

        // Months stay locked when the part is turned off, so they can still be seen and opened.
        var owner = new AuthorizeAttribute { Roles = AuthEndpoints.OwnerRole };
        var months = api.MapGroup("/months").OrganizationsOnly();
        months.MapGet("", (MonthClosingService s, CancellationToken ct) => s.ListAsync(ct)).RequireAuthorization(owner);
        months.MapPost("/{month}/reopen", async (string month, ReasonRequest r, MonthClosingService s, CancellationToken ct) => { await s.ReopenAsync(month, r.Reason, ct); return Results.NoContent(); }).RequireAuthorization(owner);
        api.MapGroup("/months").OrganizationsOnly().NeedsPart(OrganizationPart.MonthClosing)
            .MapPost("/{month}/close", async (string month, MonthClosingService s, CancellationToken ct) => { await s.CloseAsync(month, ct); return Results.NoContent(); }).RequireAuthorization(owner);
    }

    private static async Task<UploadedFile> ReadAsync(HttpRequest http, CancellationToken ct) =>
        await BillEndpoints.ReadFileAsync((await http.ReadFormAsync(ct)).Files["file"], ct) ?? throw new DomainException("Choose a file.");

    private static IResult Done(bool found) => found ? Results.NoContent() : Results.NotFound();
}
