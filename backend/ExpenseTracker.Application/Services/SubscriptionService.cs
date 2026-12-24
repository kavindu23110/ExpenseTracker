using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.Records;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Application.Services;

/// <summary>The services an organization pays for, and the bill each renewal adds.</summary>
public sealed class SubscriptionService(IStore<Subscription> subscriptions, IStore<Bill> bills, IBillRepository history, IStore<RecurringBill> recurring, IStore<ShopAlias> aliases, IStore<AppUser> users, IStore<MonthClosing> closings,
    CategoryService categories, OrganizationRecords records, CurrentOrganization organization, ApprovalNotices notices, ITodayProvider today, IOptions<BillOptions> options)
{
    // Far more than a stopped server could miss; a mistyped date must not add bills for years.
    private const int MaxMissedRenewals = 24;

    /// <summary>Every subscription, next renewal first and cancelled ones last.</summary>
    public async Task<SubscriptionPageDto> GetAsync(CancellationToken ct)
    {
        var all = await subscriptions.ListAsync(ct);
        var counted = await history.GetAllAsync(ct);
        var files = await history.GetAttachmentsAsync(ct);
        var known = await aliases.ListAsync(ct);
        var rows = all.OrderBy(s => s.CancelledOn is not null).ThenBy(s => s.RenewsOn).Select(s => new TrackedSubscriptionDto(s.Id, s.Name, s.Supplier, s.Category, s.Cost, s.Currency, s.Rate, s.Cycle, Day(s.RenewsOn), s.NoticeDays,
            s.CancelBy is { } by ? Day(by) : null, s.Responsible, s.Users, s.Note, s.ChargedAutomatically, s.CancelledOn is { } on ? Day(on) : null, s.MonthlyCost, Money.Round(s.CostInRupees * 12 / (int)s.Cycle),
            counted.Where(b => b.SubscriptionId == s.Id).OrderByDescending(b => b.Date).Select(b => new SubscriptionBillDto(b.Id, Day(b.Date), b.Amount)).ToList(),
            files.Where(f => f.SubscriptionId == s.Id).Select(f => new AttachmentDto(f.Id, f.FileName, f.ContentType, f.By)).ToList())).ToList();
        var tracked = all.Select(s => s.Supplier).Concat((await recurring.ListAsync(ct)).Select(b => ShopAlias.Resolve(known, b.Name)));
        var suggestions = SubscriptionFinder.Find(counted, tracked, today.Today).Select(s => new SubscriptionDto(s.Merchant, s.Amount, s.DayOfMonth, s.Category, s.Months)).ToList();
        var active = rows.Where(r => r.CancelledOn is null).ToList();
        return new(active.Sum(r => r.MonthlyCost), active.Sum(r => r.YearlyCost), rows, suggestions);
    }

    /// <summary>Adds a subscription; one that renews today adds its bill at once.</summary>
    public async Task<int> AddAsync(SaveSubscriptionRequest r, CancellationToken ct)
    {
        var subscription = new Subscription(await TermsAsync(r, null, ct));
        subscriptions.Add(subscription);
        await subscriptions.SaveAsync(ct);
        await RenewDueAsync(ct);
        return subscription.Id;
    }

    /// <summary>Changes a subscription; false when it does not exist.</summary>
    public async Task<bool> ChangeAsync(int id, SaveSubscriptionRequest r, CancellationToken ct)
    {
        if (await subscriptions.FindAsync(id, ct) is not { } subscription) return false;
        subscription.Change(await TermsAsync(r, subscription.RenewsOn, ct));
        await subscriptions.SaveAsync(ct);
        await RenewDueAsync(ct);
        return true;
    }

    /// <summary>Cancels a subscription or starts it again; false when it does not exist.</summary>
    public async Task<bool> SetCancelledAsync(int id, bool cancelled, CancellationToken ct)
    {
        if (await subscriptions.FindAsync(id, ct) is not { } subscription) return false;
        if (cancelled) subscription.Cancel(today.Today);
        else subscription.Resume(today.Today);
        await subscriptions.SaveAsync(ct);
        return true;
    }

    /// <summary>Deletes a subscription that never added a bill; false when it does not exist.</summary>
    public async Task<bool> RemoveAsync(int id, CancellationToken ct)
    {
        if (await subscriptions.FindAsync(id, ct) is not { } subscription) return false;
        if ((await history.GetRecordsAsync(ct)).Concat(await history.GetDeletedAsync(ct)).Any(b => b.SubscriptionId == id)) throw new DomainException("This subscription has bills, so it can only be cancelled.");
        subscriptions.Remove(subscription);
        await subscriptions.SaveAsync(ct);
        return true;
    }

    /// <summary>Adds a bill for every renewal up to today. The renewal date moves in the same save, so each bill is added once.</summary>
    public async Task RenewDueAsync(CancellationToken ct)
    {
        if (!await records.HasAsync(OrganizationPart.Subscriptions, ct)) return;
        var due = (await subscriptions.ListAsync(ct)).Where(s => s.CancelledOn is null && s.RenewsOn <= today.Today).ToList();
        if (due.Count == 0) return;
        var paysLater = await records.HasAsync(OrganizationPart.SupplierBills, ct);
        var limit = (await records.SettingsAsync(ct)).ApprovalLimit;
        var known = await aliases.ListAsync(ct);
        var saved = (await bills.ListAsync(ct)).Where(b => b.DeletedOn is null).ToList();
        var closed = (await closings.ListAsync(ct)).Where(c => c.ReopenedOn is null).Select(c => c.Month).ToHashSet();
        var added = new List<Bill>();
        foreach (var s in due)
        {
            for (var i = 0; i < MaxMissedRenewals && s.RenewsOn <= today.Today; i++)
            {
                var date = s.Renew();
                // A renewal missed in a month closed since then is entered today.
                if (closed.Contains(MonthClosing.FirstDay(date))) date = today.Today;
                var content = new BillContent(BillLanguage.English, s.Supplier, null, null, null, null, date, null, null, null, null, [new BillItem(s.Name, 1, s.CostInRupees)], []);
                var bill = Bill.Create(content, s.Supplier, date, s.CostInRupees, s.Category, scanned: false, null);
                bill.MergeShop(ShopAlias.Resolve(known, bill.Merchant));
                // Someone may have entered this renewal by hand already.
                if (saved.FirstOrDefault(b => b.SubscriptionId is null && bill.IsDuplicateOf(b)) is { } same) { same.LinkSubscription(s.Id); continue; }
                bill.SetExtras(new BillExtras(!s.ChargedAutomatically && paysLater ? date : null, Currency: s.Currency, ForeignAmount: s.Currency is null ? null : s.Cost, Rate: s.Rate));
                if (s.ChargedAutomatically) bill.SetPaidFrom(new PaymentSource(PaidFrom.BankOrCard));
                bill.LinkSubscription(s.Id);
                // Money that is already gone can't wait for approval.
                bill.CheckLimit(limit, trusted: s.ChargedAutomatically);
                bills.Add(bill);
                added.Add(bill);
            }
        }
        await subscriptions.SaveAsync(ct);
        foreach (var bill in added.Where(b => b.Status == BillStatus.Waiting)) notices.Waiting(organization.Info, bill.Id);
    }

    /// <summary>Renewals and last days to cancel coming up, each with who looks after it.</summary>
    public async Task<IReadOnlyList<(string Text, string? Responsible)>> ComingUpAsync(CancellationToken ct)
    {
        if (!await records.HasAsync(OrganizationPart.Subscriptions, ct)) return [];
        var (now, soon) = (today.Today, today.Today.AddDays(options.Value.ReminderDays));
        var texts = new List<(string, string?)>();
        foreach (var s in (await subscriptions.ListAsync(ct)).Where(s => s.CancelledOn is null).OrderBy(s => s.RenewsOn))
        {
            if (s.CancelBy is { } by && by >= now && by <= soon) texts.Add(($"The last day to cancel {s.Name} is {Day(by)}. It renews on {Day(s.RenewsOn)} for Rs {s.CostInRupees:N0}.", s.Responsible));
            else if (s.RenewsOn >= now && s.RenewsOn <= soon) texts.Add(($"{s.Name} renews on {Day(s.RenewsOn)} for Rs {s.CostInRupees:N0}.", s.Responsible));
        }
        return texts;
    }

    private async Task<SubscriptionTerms> TermsAsync(SaveSubscriptionRequest r, DateOnly? before, CancellationToken ct)
    {
        await categories.RequireAsync(r.Category, ct);
        var renews = SupplierBillService.ParseDay(r.RenewsOn, "Enter the next renewal date.");
        if (renews < today.Today && renews != before) throw new DomainException("The next renewal can't be in the past.");
        string? responsible = null;
        if (!string.IsNullOrWhiteSpace(r.Responsible)) responsible = (await users.ListAsync(ct)).FirstOrDefault(u => string.Equals(u.Name, r.Responsible.Trim(), StringComparison.OrdinalIgnoreCase))?.Name ?? throw new DomainException("Choose a member.");
        var shop = ShopAlias.SavedSpelling((await history.GetRecordsAsync(ct)).Select(b => b.Merchant), r.Supplier ?? "");
        return new(r.Name, ShopAlias.Resolve(await aliases.ListAsync(ct), shop), r.Category!, r.Cost, r.Currency, r.Rate, r.Cycle, renews, r.NoticeDays, responsible, r.Users, r.Note, r.ChargedAutomatically);
    }

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd");
}
