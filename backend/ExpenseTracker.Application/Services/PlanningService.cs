using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.Records;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Application.Services;

/// <summary>Budgets, savings goals and recurring bills.</summary>
public sealed class PlanningService(
    IBillRepository billHistory,
    IStore<Bill> billStore,
    IStore<Budget> budgets,
    IStore<SavingsGoal> goals,
    IStore<RecurringBill> recurring,
    IStore<ShopAlias> shopAliases,
    IStore<Subscription> tracked,
    CategoryService categories,
    OrganizationRecords records,
    CurrentOrganization organization,
    CurrentMember member,
    ApprovalNotices notices,
    ITodayProvider today,
    IOptions<BillOptions> options)
{
    /// <summary>Builds the planning page for the current month.</summary>
    public async Task<PlanningDto> GetAsync(CancellationToken ct)
    {
        var now = today.Today;
        var limits = (await budgets.ListAsync(ct)).ToDictionary(b => b.Category, b => b.MonthlyLimit);
        var history = await billHistory.GetAllAsync(ct);
        var spent = history.Where(b => b.Date.Year == now.Year && b.Date.Month == now.Month)
            .SelectMany(b => b.AmountByCategory()).GroupBy(c => c.Category).ToDictionary(g => g.Key, g => g.Sum(c => c.Amount));
        var all = await categories.AllAsync(ct);
        var rows = all.Select(c =>
        {
            var used = spent.GetValueOrDefault(c);
            decimal? limit = limits.TryGetValue(c, out var l) ? l : null;
            return new BudgetRowDto(c, limit, used, limit is { } m ? Percent(used, m) : 0, limit is { } max && used > max);
        }).ToList();
        var goalRows = (await goals.ListAsync(ct)).OrderBy(g => g.DueDate)
            .Select(g => new SavingsGoalDto(g.Id, g.Name, g.Target, g.DueDate.ToString("yyyy-MM-dd"), g.Saved, g.MonthlyNeeded(now), Percent(g.Saved, g.Target))).ToList();
        var reminderDays = options.Value.ReminderDays;
        var logged = history.Where(b => b.RecurringBillId is not null).ToLookup(b => b.RecurringBillId!.Value);
        var billRows = (await recurring.ListAsync(ct)).OrderBy(b => b.DueDate(now))
            .Select(b => ToDto(b, logged[b.Id], now, reminderDays)).ToList();
        var known = await shopAliases.ListAsync(ct);
        return new PlanningDto(now.ToString("yyyy-MM"), all, rows, goalRows, billRows,
            billRows.Count(b => b.Status is RecurringBill.Overdue or RecurringBill.DueSoon), await categories.CustomAsync(ct),
            SubscriptionFinder.Find(history, billRows.SelectMany(b => logged[b.Id].Select(p => p.Merchant).Append(ShopAlias.Resolve(known, b.Name))).Concat((await tracked.ListAsync(ct)).Select(s => s.Supplier)), now)
                .Select(s => new SubscriptionDto(s.Merchant, s.Amount, s.DayOfMonth, s.Category, s.Months)).ToList());
    }

    /// <summary>Sets or removes a category's budget.</summary>
    public async Task SetBudgetAsync(SetBudgetRequest r, CancellationToken ct)
    {
        var existing = (await budgets.ListAsync(ct)).FirstOrDefault(b => b.Category == r.Category);
        if (r.Limit is null)
        {
            if (existing is not null) budgets.Remove(existing);
        }
        else if (existing is null)
        {
            await categories.RequireAsync(r.Category, ct);
            budgets.Add(new Budget(r.Category!, r.Limit.Value));
        }
        else existing.ChangeLimit(r.Limit.Value);
        await budgets.SaveAsync(ct);
    }

    /// <summary>Creates a savings goal.</summary>
    public async Task AddGoalAsync(AddGoalRequest r, CancellationToken ct)
    {
        if (!DateOnly.TryParseExact(r.DueDate, "yyyy-MM-dd", out var due)) throw new DomainException("Choose a due date.");
        goals.Add(new SavingsGoal(r.Name, r.Target, due));
        await goals.SaveAsync(ct);
    }

    /// <summary>Adds to or takes from a goal; false when it does not exist.</summary>
    public async Task<bool> AddSavingAsync(int id, decimal amount, CancellationToken ct)
    {
        if (await goals.FindAsync(id, ct) is not { } goal) return false;
        goal.AddSaving(amount);
        await goals.SaveAsync(ct);
        return true;
    }

    /// <summary>Deletes a goal; false when it does not exist.</summary>
    public async Task<bool> RemoveGoalAsync(int id, CancellationToken ct)
    {
        if (await goals.FindAsync(id, ct) is not { } goal) return false;
        goals.Remove(goal);
        await goals.SaveAsync(ct);
        return true;
    }

    /// <summary>Creates a recurring bill.</summary>
    public async Task AddRecurringAsync(AddRecurringBillRequest r, CancellationToken ct)
    {
        await categories.RequireAsync(r.Category, ct);
        var bill = new RecurringBill(r.Name, r.Amount, r.DayOfMonth, r.Category);
        bill.AddUnpaid(r.AddsUnpaid && await PaysLaterAsync(ct));
        recurring.Add(bill);
        await recurring.SaveAsync(ct);
    }

    /// <summary>Changes a recurring bill for the chosen months; false when it does not exist.</summary>
    public async Task<bool> EditRecurringAsync(int id, EditRecurringBillRequest r, CancellationToken ct)
    {
        if (await recurring.FindAsync(id, ct) is not { } bill) return false;
        await categories.RequireAsync(r.Category, ct);
        var from = ParseMonth(r.From) ?? throw new DomainException("Choose the first month to change.");
        var until = ParseMonth(r.Until);
        bill.Rename(r.Name);
        if (await PaysLaterAsync(ct)) bill.AddUnpaid(r.AddsUnpaid);
        bill.Change(new RecurringTerms(r.Amount, r.DayOfMonth, r.Category), from, until);
        if (r.UpdateLoggedAmount || r.UpdateLoggedCategory)
        {
            foreach (var payment in (await billStore.ListAsync(ct)).Where(b => b.RecurringBillId == id && b.IsPlainPayment && b.DeletedOn is null && b.Date >= from && (until is null || b.Date < until.Value.AddMonths(1))))
            {
                if (r.UpdateLoggedAmount && payment.Amount != r.Amount)
                {
                    if (payment.Payments.Any(p => p.CashBoxId is not null)) throw new DomainException($"The payment on {payment.Date:yyyy-MM-dd} came from petty cash. Change that bill by itself.");
                    var before = payment.Amount;
                    payment.CorrectAmount(r.Amount);
                    if (records.Available) payment.RecheckLimit((await records.SettingsAsync(ct)).ApprovalLimit, member.IsOwner, before);
                }
                if (r.UpdateLoggedCategory) payment.ChangeCategory(r.Category);
            }
        }
        await recurring.SaveAsync(ct);
        return true;
    }

    /// <summary>Deletes a recurring bill; expenses already logged stay. False when it does not exist.</summary>
    public async Task<bool> RemoveRecurringAsync(int id, CancellationToken ct)
    {
        if (await recurring.FindAsync(id, ct) is not { } bill) return false;
        recurring.Remove(bill);
        await recurring.SaveAsync(ct);
        return true;
    }

    /// <summary>Marks this month's bill paid and logs it as an expense; false when it does not exist.</summary>
    public async Task<bool> PayAsync(int id, decimal? amount, CancellationToken ct)
    {
        if (await recurring.FindAsync(id, ct) is not { } bill) return false;
        await LogAsync(bill, amount, ct);
        return true;
    }

    /// <summary>Adds this month's unpaid bill of every recurring bill that is due soon and set to do so.</summary>
    public async Task AddUnpaidDueAsync(CancellationToken ct)
    {
        if (!await PaysLaterAsync(ct)) return;
        var now = today.Today;
        foreach (var bill in (await recurring.ListAsync(ct)).Where(b => b.AddsUnpaid && b.Status(now, options.Value.ReminderDays) is RecurringBill.DueSoon or RecurringBill.Overdue).ToList()) await LogAsync(bill, null, ct);
    }

    private Task<bool> PaysLaterAsync(CancellationToken ct) => records.HasAsync(OrganizationPart.SupplierBills, ct);

    private async Task LogAsync(RecurringBill bill, decimal? amount, CancellationToken ct)
    {
        var now = today.Today;
        var terms = bill.TermsOn(now);
        var paid = amount ?? terms.Amount;
        bill.MarkPaid(now);
        var content = new BillContent(BillLanguage.English, bill.Name, null, null, null, null, now, null, null, null, null, [new BillItem(bill.Name, 1, paid)], []);
        var expense = Bill.Create(content, bill.Name, now, paid, terms.Category, scanned: false, null);
        expense.MergeShop(ShopAlias.Resolve(await shopAliases.ListAsync(ct), expense.Merchant));
        expense.LinkRecurring(bill.Id);
        if (bill.AddsUnpaid && await PaysLaterAsync(ct)) expense.SetExtras(new BillExtras(bill.DueDate(now) < now ? now : bill.DueDate(now)));
        if (records.Available) expense.CheckLimit((await records.SettingsAsync(ct)).ApprovalLimit, member.IsOwner);
        billStore.Add(expense);
        await recurring.SaveAsync(ct);
        if (expense.Status == BillStatus.Waiting) notices.Waiting(organization.Info, expense.Id);
    }

    private static RecurringBillDto ToDto(RecurringBill b, IEnumerable<Bill> payments, DateOnly now, int reminderDays)
    {
        var terms = b.TermsOn(now);
        return new(b.Id, b.Name, terms.Amount, terms.DayOfMonth, terms.Category, b.DueDate(now).ToString("yyyy-MM-dd"), b.Status(now, reminderDays),
            b.UpcomingChanges(now).Select(u => new RecurringTermsDto(u.Month.ToString("yyyy-MM"), u.Terms.Amount, u.Terms.DayOfMonth, u.Terms.Category)).ToList(),
            payments.Where(p => p.IsPlainPayment).OrderBy(p => p.Date).Select(p => new LoggedPaymentDto(p.Date.ToString("yyyy-MM-dd"), p.Amount, p.Category)).ToList(), b.AddsUnpaid);
    }

    private static DateOnly? ParseMonth(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateOnly.TryParseExact(value + "-01", "yyyy-MM-dd", out var month) ? month : throw new DomainException("Choose a valid month.");
    }

    private static int Percent(decimal part, decimal whole) => whole == 0 ? 0 : (int)Math.Round(part / whole * 100, MidpointRounding.AwayFromZero);
}
