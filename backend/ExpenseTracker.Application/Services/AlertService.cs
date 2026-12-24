using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain.Household;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Application.Services;

/// <summary>Budgets running out, bills due and food about to expire, in the app and as a daily WhatsApp message.</summary>
public sealed class AlertService(
    PlanningService planning,
    PettyCashService cash,
    SupplierBillService suppliers,
    SubscriptionService subscriptions,
    RecordListService lists,
    PlanLimits limits,
    IStore<PantryItem> pantry,
    IStore<AppUser> users,
    IStore<AlertDigest> digests,
    WhatsAppConfigService whatsAppConfig,
    IWhatsAppClient whatsApp,
    ITodayProvider today,
    IOptions<BillOptions> options,
    ILogger<AlertService> logger)
{
    /// <summary>A budget this far used gets a warning.</summary>
    public const int BudgetWarnPercent = 90;

    /// <summary>Everything needing attention today.</summary>
    public async Task<IReadOnlyList<AlertDto>> GetAsync(CancellationToken ct)
    {
        var plan = await planning.GetAsync(ct);
        var alerts = new List<AlertDto>();
        foreach (var b in plan.Budgets.Where(b => b.Limit is not null && (b.Over || b.Percent >= BudgetWarnPercent)))
            alerts.Add(new("budget", b.Over ? $"{b.Category} is over budget: Rs {b.Spent:N0} of Rs {b.Limit:N0}." : $"{b.Category} has used {b.Percent}% of its budget."));
        foreach (var r in plan.Bills.Where(b => b.Status is RecurringBill.Overdue or RecurringBill.DueSoon))
            alerts.Add(new("bill", r.Status == RecurringBill.Overdue ? $"{r.Name} (Rs {r.Amount:N0}) was due on {r.DueDate}." : $"{r.Name} (Rs {r.Amount:N0}) is due on {r.DueDate}."));
        var soon = today.Today.AddDays(PantryService.ExpirySoonDays);
        foreach (var p in (await pantry.ListAsync(ct)).Where(p => p.ExpiresBy(soon)).OrderBy(p => p.Expiry))
            alerts.Add(new("expiry", p.Expiry < today.Today ? $"{p.Name} expired on {p.Expiry:yyyy-MM-dd}." : $"{p.Name} expires on {p.Expiry:yyyy-MM-dd}."));
        foreach (var (text, holder) in await cash.LowAsync(ct)) alerts.Add(new("cash", text, holder));
        foreach (var text in await suppliers.DueAsync(ct)) alerts.Add(new("supplier", text));
        foreach (var (text, responsible) in await subscriptions.ComingUpAsync(ct)) alerts.Add(new("subscription", text, responsible));
        foreach (var text in await lists.BudgetsRunningOutAsync(ct)) alerts.Add(new("project", text));
        if (await limits.NewsAsync(ct) is { } news) alerts.Add(new("plan", news));
        return alerts;
    }

    /// <summary>The alerts about areas a member may see.</summary>
    public async Task<IReadOnlyList<AlertDto>> GetForAsync(int memberId, CancellationToken ct) =>
        await users.FindAsync(memberId, ct) is { } member ? VisibleTo(member, await GetAsync(ct)) : [];

    private static List<AlertDto> VisibleTo(AppUser member, IReadOnlyList<AlertDto> alerts) =>
        !member.Has(Feature.Reminders) ? [] : alerts.Where(a => a.Kind switch
        {
            "expiry" => member.AccessTo(AppArea.Shopping) >= AccessLevel.View && member.Has(Feature.Pantry),
            "cash" or "subscription" => member.IsOwner || string.Equals(a.Holder, member.Name, StringComparison.OrdinalIgnoreCase),
            "plan" => member.IsOwner,
            "supplier" or "project" => member.AccessTo(AppArea.Expenses) >= AccessLevel.View,
            _ => member.AccessTo(AppArea.Budgets) >= AccessLevel.View,
        }).ToList();

    /// <summary>Sends today's alerts once to every member with a linked number, after the morning hour.</summary>
    public async Task SendDailyAsync(int localHour, CancellationToken ct)
    {
        if (localHour < options.Value.AlertHour) return;
        var day = today.Today.ToString("yyyy-MM-dd");
        if ((await digests.ListAsync(ct)).Any(d => d.Day == day)) return;
        if (!(await whatsAppConfig.GetAsync(ct)).IsConfigured) return;
        var alerts = await GetAsync(ct);
        digests.Add(new AlertDigest(day));
        await digests.SaveAsync(ct);
        if (alerts.Count == 0) return;
        foreach (var member in await users.ListAsync(ct))
        {
            var visible = VisibleTo(member, alerts);
            if (member.WhatsAppNumber is not { } number || visible.Count == 0) continue;
            var text = "Expense Tracker reminders:\n" + string.Join("\n", visible.Select(a => "• " + a.Text));
            try { await whatsApp.SendTextAsync(number, text, ct); }
            catch (Exception e) when (e is not OperationCanceledException) { logger.LogWarning(e, "A reminder could not be sent on WhatsApp."); }
        }
    }
}
