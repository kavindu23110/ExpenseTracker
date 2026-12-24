using System.Text.Json;
using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Household;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.Api;

/// <summary>The HTTP surface; endpoints only translate to and from application services.</summary>
public static class BillEndpoints
{
    /// <summary>Maps every API route.</summary>
    public static void MapBillEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();

        api.MapHouseholdEndpoints();
        api.MapOrganizationEndpoints();
        api.MapPettyCashEndpoints();
        api.MapRecordEndpoints();
        api.MapClosingEndpoints();

        var bills = api.MapArea(AppArea.Expenses);
        var exports = api.MapArea(AppArea.Expenses).Needs(Feature.ExportBills);
        var scans = api.MapArea(AppArea.Expenses).Needs(Feature.ScanBills);
        var removals = api.MapArea(AppArea.Expenses).Needs(Feature.DeleteBills);
        bills.MapGet("/dashboard", ([AsParameters] DashboardQuery q, IDashboardService s, CancellationToken ct) => s.GetAsync(q, ct));

        bills.MapGet("/bills/{id:int}", async (int id, IBillFilingService s, CancellationToken ct) =>
            await s.GetAsync(id, ct) is { } bill ? Results.Ok(bill) : Results.NotFound());

        bills.MapGet("/bills/{id:int}/file", async (int id, HttpContext http, IBillFilingService s, CancellationToken ct) =>
        {
            var file = await s.GetFileAsync(id, ct);
            if (file is null) return Results.NotFound();
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(file.Data, file.ContentType);
        });

        bills.MapPost("/bills", async (HttpRequest http, IBillFilingService s, CancellationToken ct) =>
        {
            var form = await http.ReadFormAsync(ct);
            var json = form["bill"].ToString();
            var request = TryParse(json) ?? throw new DomainException("The bill data was not valid.");
            var id = await s.SaveAsync(request, await ReadFileAsync(form.Files["file"], ct), ct);
            return Results.Created($"/api/bills/{id}", new { id });
        });

        exports.MapGet("/bills/export", async (DateOnly? from, DateOnly? to, IBillFilingService s, CancellationToken ct) =>
        {
            var csv = await s.ExportCsvAsync(from, to, ct);
            return PettyCashEndpoints.CsvFile(csv, $"bills-{from?.ToString("yyyy-MM-dd") ?? "start"}-to-{to?.ToString("yyyy-MM-dd") ?? "now"}.csv");
        });

        bills.MapPut("/bills/{id:int}", async (int id, EditBillRequest r, IBillFilingService s, CancellationToken ct) =>
            await s.EditAsync(id, r, ct) ? Results.NoContent() : Results.NotFound());

        removals.MapDelete("/bills/{id:int}", async (int id, IBillFilingService s, CancellationToken ct) =>
            await s.RemoveAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        bills.MapPut("/bills/{id:int}/category", async (int id, ChangeBillCategoryRequest r, IBillFilingService s, CancellationToken ct) =>
            await s.ChangeCategoryAsync(id, r.Category, ct) ? Results.NoContent() : Results.NotFound());

        bills.MapPost("/item-mappings", async (ItemMappingRequest request, IItemMappingService s, CancellationToken ct) =>
        {
            await s.DecideAsync(request, ct);
            return Results.NoContent();
        });

        bills.MapGet("/shops", (ShopService s, CancellationToken ct) => s.ListAsync(ct));
        bills.MapPost("/shops/merge", async (MergeShopsRequest r, ShopService s, CancellationToken ct) => { await s.MergeAsync(r, ct); return Results.NoContent(); });
        bills.MapPost("/shops/different", async (DifferentShopsRequest r, ShopService s, CancellationToken ct) => { await s.KeepApartAsync(r, ct); return Results.NoContent(); });
        bills.MapPost("/shops/separate", async (SeparateShopRequest r, ShopService s, CancellationToken ct) =>
            await s.SeparateAsync(r.Name, ct) ? Results.NoContent() : Results.NotFound());

        scans.MapPost("/scan", async (HttpRequest http, IBillScanService s, CancellationToken ct) =>
        {
            var form = await http.ReadFormAsync(ct);
            var file = await ReadFileAsync(form.Files["file"], ct) ?? throw new DomainException("Choose a file to scan.");
            return Results.Ok(await s.ScanAsync(file, form["lang"].ToString(), ct));
        });
    }

    private static SaveBillRequest? TryParse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<SaveBillRequest>(json, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Reads an uploaded file; null when there is none.</summary>
    public static async Task<UploadedFile?> ReadFileAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null) return null;
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        return new UploadedFile(Path.GetFileName(file.FileName), ms.ToArray());
    }
}
