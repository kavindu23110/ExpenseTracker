using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Api;

/// <summary>Routes for budgets, goals, recurring bills, prices and pantry.</summary>
public static class HouseholdEndpoints
{
    /// <summary>Maps the routes under a protected group.</summary>
    public static void MapHouseholdEndpoints(this IEndpointRouteBuilder api)
    {
        var statistics = api.MapArea(AppArea.Expenses).Needs(Feature.Statistics);
        var prices = api.MapArea(AppArea.Expenses).Needs(Feature.Prices);
        var balances = api.MapArea(AppArea.Expenses).Needs(Feature.WhoOwesWhom);
        var budgets = api.MapArea(AppArea.Budgets);
        var shopping = api.MapArea(AppArea.Shopping);
        var toBuy = api.MapArea(AppArea.Shopping).Needs(Feature.ToBuyList);
        var pantry = api.MapArea(AppArea.Shopping).Needs(Feature.Pantry);
        // A category can also be added while entering a bill.
        var categories = api.MapArea(AppArea.Budgets, AppArea.Expenses);

        budgets.MapGet("/planning", (PlanningService s, CancellationToken ct) => s.GetAsync(ct));
        categories.MapPost("/categories", async (AddCategoryRequest r, CategoryService s, CancellationToken ct) => { await s.AddAsync(r.Name, ct); return Results.NoContent(); });
        budgets.MapDelete("/categories/{name}", async (string name, CategoryService s, CancellationToken ct) => Done(await s.RemoveAsync(name, ct)));
        budgets.MapPut("/budgets", async (SetBudgetRequest r, PlanningService s, CancellationToken ct) => { await s.SetBudgetAsync(r, ct); return Results.NoContent(); });
        budgets.MapPost("/goals", async (AddGoalRequest r, PlanningService s, CancellationToken ct) => { await s.AddGoalAsync(r, ct); return Results.NoContent(); });
        budgets.MapPost("/goals/{id:int}/savings", async (int id, GoalSavingRequest r, PlanningService s, CancellationToken ct) => Done(await s.AddSavingAsync(id, r.Amount, ct)));
        budgets.MapDelete("/goals/{id:int}", async (int id, PlanningService s, CancellationToken ct) => Done(await s.RemoveGoalAsync(id, ct)));
        budgets.MapPost("/recurring", async (AddRecurringBillRequest r, PlanningService s, CancellationToken ct) => { await s.AddRecurringAsync(r, ct); return Results.NoContent(); });
        budgets.MapPost("/recurring/{id:int}/pay", async (int id, PayBillRequest r, PlanningService s, CancellationToken ct) => Done(await s.PayAsync(id, r.Amount, ct)));
        budgets.MapPut("/recurring/{id:int}", async (int id, EditRecurringBillRequest r, PlanningService s, CancellationToken ct) => Done(await s.EditRecurringAsync(id, r, ct)));
        budgets.MapDelete("/recurring/{id:int}", async (int id, PlanningService s, CancellationToken ct) => Done(await s.RemoveRecurringAsync(id, ct)));

        statistics.MapGet("/statistics", (StatisticsService s, CancellationToken ct) => s.GetAsync(ct));
        prices.MapGet("/prices", (PriceHistoryService s, CancellationToken ct) => s.GetAsync(ct));

        // The pantry and shopping list come together; a part that is turned off arrives empty.
        shopping.MapGet("/pantry", async (System.Security.Claims.ClaimsPrincipal user, AuthService auth, PantryService s, CancellationToken ct) =>
        {
            var off = (await auth.FindAsync(AuthEndpoints.CurrentId(user) ?? 0, ct))?.FeaturesOff ?? [];
            var both = await s.GetAsync(ct);
            if (off.Contains("pantry")) both = both with { Pantry = [] };
            return off.Contains("toBuyList") ? both with { Shopping = [] } : both;
        });
        pantry.MapPut("/pantry/{id:int}/details", async (int id, SetPantryDetailsRequest r, PantryService s, CancellationToken ct) => Done(await s.SetDetailsAsync(id, r, ct)));
        balances.MapGet("/balances", (BalanceService s, CancellationToken ct) => s.GetAsync(ct));
        balances.MapPost("/settlements", async (AddSettlementRequest r, BalanceService s, CancellationToken ct) => { await s.AddAsync(r, ct); return Results.NoContent(); });
        balances.MapDelete("/settlements/{id:int}", async (int id, BalanceService s, CancellationToken ct) => Done(await s.RemoveAsync(id, ct)));
        api.MapGet("/alerts", (System.Security.Claims.ClaimsPrincipal user, AlertService s, CancellationToken ct) => s.GetForAsync(AuthEndpoints.CurrentId(user) ?? 0, ct));
        statistics.MapGet("/charts", (CustomChartService s, CancellationToken ct) => s.ListAsync(ct));
        statistics.MapPost("/charts/preview", (CustomChartRequest r, CustomChartService s, CancellationToken ct) => s.PreviewAsync(r, ct)).OnlyReads();
        statistics.MapPost("/charts", async (CustomChartRequest r, System.Security.Claims.ClaimsPrincipal user, CustomChartService s, CancellationToken ct) => Results.Ok(new { id = await s.AddAsync(r, user.Identity?.Name ?? "", ct) }));
        statistics.MapPut("/charts/{id:int}", async (int id, CustomChartRequest r, CustomChartService s, CancellationToken ct) => Done(await s.UpdateAsync(id, r, ct)));
        statistics.MapDelete("/charts/{id:int}", async (int id, CustomChartService s, CancellationToken ct) => Done(await s.RemoveAsync(id, ct)));
        statistics.MapGet("/superset", (ISupersetClient s, CurrentOrganization org) => EmbedFor(s, org));
        statistics.MapPost("/superset/guest-token", async (System.Security.Claims.ClaimsPrincipal user, ISupersetClient s, CurrentOrganization org, ILoggerFactory logs, CancellationToken ct) =>
        {
            if (!EmbedFor(s, org).Enabled) return Results.NotFound();
            try
            {
                return Results.Ok(new { token = await s.GetGuestTokenAsync(user.Identity?.Name ?? "member", ct) });
            }
            catch (HttpRequestException e)
            {
                logs.CreateLogger("Superset").LogError(e, "Superset refused a guest token request");
                return Results.Problem("The charts service isn't answering. Try again later.", statusCode: StatusCodes.Status502BadGateway);
            }
        }).OnlyReads();
        pantry.MapPut("/pantry/categories", async (SetPantryCategoriesRequest r, PantryService s, CancellationToken ct) => { await s.SetPantryCategoriesAsync(r.Categories, ct); return Results.NoContent(); });
        pantry.MapPost("/pantry", async (AddPantryRequest r, PantryService s, CancellationToken ct) => { await s.AddAsync(r, ct); return Results.NoContent(); });
        pantry.MapPost("/pantry/{id:int}/adjust", async (int id, AdjustPantryRequest r, PantryService s, CancellationToken ct) => Done(await s.AdjustAsync(id, r.Change, ct)));
        pantry.MapPut("/pantry/{id:int}/qty", async (int id, SetPantryQtyRequest r, PantryService s, CancellationToken ct) => Done(await s.SetQtyAsync(id, r.Qty, ct)));
        pantry.MapPost("/pantry/{id:int}/use-up", async (int id, PantryService s, CancellationToken ct) => Done(await s.UseUpAsync(id, ct)));
        pantry.MapDelete("/pantry/{id:int}", async (int id, PantryService s, CancellationToken ct) => Done(await s.RemoveAsync(id, ct)));
        toBuy.MapGet("/shopping/suggestions", (PantryService s, CancellationToken ct) => s.GetSuggestionsAsync(ct));
        toBuy.MapGet("/shopping/last-month", (PantryService s, CancellationToken ct) => s.GetLastMonthAsync(ct));
        toBuy.MapGet("/shopping/known", (PantryService s, CancellationToken ct) => s.GetKnownItemsAsync(ct));
        toBuy.MapPost("/shopping", async (AddShoppingRequest r, PantryService s, CancellationToken ct) => { await s.AddShoppingAsync(r.Name, ct); return Results.NoContent(); });
        toBuy.MapPut("/shopping/{id:int}", async (int id, SetDoneRequest r, PantryService s, CancellationToken ct) => Done(await s.SetDoneAsync(id, r.Done, ct)));
        toBuy.MapPut("/shopping/{id:int}/amount", async (int id, SetShoppingAmountRequest r, PantryService s, CancellationToken ct) => Done(await s.SetShoppingAmountAsync(id, r.Qty, r.Unit, ct)));
        toBuy.MapDelete("/shopping/{id:int}", async (int id, PantryService s, CancellationToken ct) => Done(await s.RemoveShoppingAsync(id, ct)));

    }

    // Superset reads the first organization's database, so nobody else may see its charts.
    private static SupersetEmbedDto EmbedFor(ISupersetClient superset, CurrentOrganization organization) => organization.Info.IsFirst ? superset.Embed : new(false, null, null);

    private static IResult Done(bool found) => found ? Results.NoContent() : Results.NotFound();
}
