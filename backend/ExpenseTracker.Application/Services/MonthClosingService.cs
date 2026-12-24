using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Cash;
using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.Records;

namespace ExpenseTracker.Application.Services;

/// <summary>Closing months and opening them again. The database refuses changes to a closed month, whichever part of the app makes them.</summary>
public sealed class MonthClosingService(IStore<MonthClosing> closings, IBillRepository bills, IStore<CashMovement> movements, IStore<CashAdvance> advances, IStore<CashBox> boxes, IStore<CashCount> counts, BankService bank, OrganizationRecords records, CurrentMember member, ITodayProvider today, TimeProvider clock)
{
    /// <summary>Every month that is over since the first record, newest first, with what is unfinished in the open ones.</summary>
    public async Task<IReadOnlyList<MonthDto>> ListAsync(CancellationToken ct)
    {
        var saved = await bills.GetRecordsAsync(ct);
        var moved = await movements.ListAsync(ct);
        var history = (await closings.ListAsync(ct)).OrderBy(c => c.Id).ToLookup(c => c.Month);
        var starts = saved.Select(b => b.Date).Concat(moved.Select(m => m.Date)).Concat(history.Select(h => h.Key)).ToList();
        if (starts.Count == 0) return [];
        var given = await advances.ListAsync(ct);
        var openBoxes = (await boxes.ListAsync(ct)).Where(b => !b.IsClosed).ToList();
        var counted = await counts.ListAsync(ct);
        var lines = await records.HasAsync(OrganizationPart.BankMatching, ct) ? await bank.OpenByMonthAsync(ct) : null;
        var byMonth = saved.ToLookup(b => MonthClosing.FirstDay(b.Date));
        var months = new List<MonthDto>();
        for (var month = MonthClosing.FirstDay(today.Today).AddMonths(-1); month >= MonthClosing.FirstDay(starts.Min()); month = month.AddMonths(-1))
        {
            var isClosed = history[month].Any(c => c.ReopenedOn is null);
            var end = month.AddMonths(1);
            var checks = isClosed ? null : new MonthChecksDto(byMonth[month].Count(b => b.Status == BillStatus.Waiting), given.Count(a => a.IsOpen && a.Date < end),
                openBoxes.Where(b => moved.Any(m => m.BoxId == b.Id && m.Date < end) && !counted.Any(c => c.BoxId == b.Id && c.Date >= month)).Select(b => b.Name).ToList(), lines?[month].Count() ?? 0);
            var counting = byMonth[month].Where(b => b.Counts).ToList();
            months.Add(new(month.ToString("yyyy-MM"), isClosed, counting.Count, counting.Sum(b => b.Amount), checks, history[month].Select(c => new MonthClosingDto(c.ClosedBy, c.ClosedOn, c.ReopenedBy, c.ReopenedOn, c.Reason)).ToList()));
        }

        return months;
    }

    /// <summary>Closes a month.</summary>
    public async Task CloseAsync(string month, CancellationToken ct)
    {
        var day = Parse(month);
        if (await OpenClosingAsync(day, ct) is not null) throw new DomainException("This month is already closed.");
        closings.Add(new MonthClosing(day, today.Today, member.RequireName(), clock.GetUtcNow()));
        await closings.SaveAsync(ct);
    }

    /// <summary>Opens a closed month again, with the reason.</summary>
    public async Task ReopenAsync(string month, string? reason, CancellationToken ct)
    {
        var closing = await OpenClosingAsync(Parse(month), ct) ?? throw new DomainException("This month is not closed.");
        closing.Reopen(reason, member.RequireName(), clock.GetUtcNow());
        await closings.SaveAsync(ct);
    }

    private async Task<MonthClosing?> OpenClosingAsync(DateOnly month, CancellationToken ct) => (await closings.ListAsync(ct)).FirstOrDefault(c => c.Month == month && c.ReopenedOn is null);

    private static DateOnly Parse(string month) => SupplierBillService.ParseDay(month + "-01", "Choose a month.");
}
