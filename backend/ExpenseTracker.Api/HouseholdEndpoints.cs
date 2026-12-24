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
        var expenses = api.MapArea(AppArea.Expenses);
        var budgets = api.MapArea(AppArea.Budgets);
        var shopping = api.MapArea(AppArea.Shopping);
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

        expenses.MapGet("/statistics", (StatisticsService s, CancellationToken ct) => s.GetAsync(ct));
        expenses.MapGet("/prices", (PriceHistoryService s, CancellationToken ct) => s.GetAsync(ct));

        shopping.MapGet("/pantry", (PantryService s, CancellationToken ct) => s.GetAsync(ct));
        shopping.MapPut("/pantry/{id:int}/details", async (int id, SetPantryDetailsRequest r, PantryService s, CancellationToken ct) => Done(await s.SetDetailsAsync(id, r, ct)));
        expenses.MapGet("/balances", (BalanceService s, CancellationToken ct) => s.GetAsync(ct));
        expenses.MapPost("/settlements", async (AddSettlementRequest r, BalanceService s, CancellationToken ct) => { await s.AddAsync(r, ct); return Results.NoContent(); });
        expenses.MapDelete("/settlements/{id:int}", async (int id, BalanceService s, CancellationToken ct) => Done(await s.RemoveAsync(id, ct)));
        api.MapGet("/alerts", (System.Security.Claims.ClaimsPrincipal user, AlertService s, CancellationToken ct) => s.GetForAsync(AuthEndpoints.CurrentId(user) ?? 0, ct));
        expenses.MapGet("/charts", (CustomChartService s, CancellationToken ct) => s.ListAsync(ct));
        expenses.MapPost("/charts/preview", (CustomChartRequest r, CustomChartService s, CancellationToken ct) => s.PreviewAsync(r, ct)).OnlyReads();
        expenses.MapPost("/charts", async (CustomChartRequest r, System.Security.Claims.ClaimsPrincipal user, CustomChartService s, CancellationToken ct) => Results.Ok(new { id = await s.AddAsync(r, user.Identity?.Name ?? "", ct) }));
        expenses.MapPut("/charts/{id:int}", async (int id, CustomChartRequest r, CustomChartService s, CancellationToken ct) => Done(await s.UpdateAsync(id, r, ct)));
        expenses.MapDelete("/charts/{id:int}", async (int id, CustomChartService s, CancellationToken ct) => Done(await s.RemoveAsync(id, ct)));
        expenses.MapGet("/superset", (ISupersetClient s) => s.Embed);
        expenses.MapPost("/superset/guest-token", async (System.Security.Claims.ClaimsPrincipal user, ISupersetClient s, ILoggerFactory logs, CancellationToken ct) =>
        {
            if (!s.Embed.Enabled) return Results.NotFound();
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
        shopping.MapPut("/pantry/categories", async (SetPantryCategoriesRequest r, PantryService s, CancellationToken ct) => { await s.SetPantryCategoriesAsync(r.Categories, ct); return Results.NoContent(); });
        shopping.MapPost("/pantry", async (AddPantryRequest r, PantryService s, CancellationToken ct) => { await s.AddAsync(r, ct); return Results.NoContent(); });
        shopping.MapPost("/pantry/{id:int}/adjust", async (int id, AdjustPantryRequest r, PantryService s, CancellationToken ct) => Done(await s.AdjustAsync(id, r.Change, ct)));
        shopping.MapPut("/pantry/{id:int}/qty", async (int id, SetPantryQtyRequest r, PantryService s, CancellationToken ct) => Done(await s.SetQtyAsync(id, r.Qty, ct)));
        shopping.MapPost("/pantry/{id:int}/use-up", async (int id, PantryService s, CancellationToken ct) => Done(await s.UseUpAsync(id, ct)));
        shopping.MapDelete("/pantry/{id:int}", async (int id, PantryService s, CancellationToken ct) => Done(await s.RemoveAsync(id, ct)));
        shopping.MapGet("/shopping/suggestions", (PantryService s, CancellationToken ct) => s.GetSuggestionsAsync(ct));
        shopping.MapGet("/shopping/last-month", (PantryService s, CancellationToken ct) => s.GetLastMonthAsync(ct));
        shopping.MapGet("/shopping/known", (PantryService s, CancellationToken ct) => s.GetKnownItemsAsync(ct));
        shopping.MapPost("/shopping", async (AddShoppingRequest r, PantryService s, CancellationToken ct) => { await s.AddShoppingAsync(r.Name, ct); return Results.NoContent(); });
        shopping.MapPut("/shopping/{id:int}", async (int id, SetDoneRequest r, PantryService s, CancellationToken ct) => Done(await s.SetDoneAsync(id, r.Done, ct)));
        shopping.MapPut("/shopping/{id:int}/amount", async (int id, SetShoppingAmountRequest r, PantryService s, CancellationToken ct) => Done(await s.SetShoppingAmountAsync(id, r.Qty, r.Unit, ct)));
        shopping.MapDelete("/shopping/{id:int}", async (int id, PantryService s, CancellationToken ct) => Done(await s.RemoveShoppingAsync(id, ct)));

    }

    private static IResult Done(bool found) => found ? Results.NoContent() : Results.NotFound();
}
