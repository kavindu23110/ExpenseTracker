using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Cash;
using ExpenseTracker.Domain.Records;

namespace ExpenseTracker.Application.Services;

/// <summary>Bank statement lines and the payments a person matched them to.</summary>
public sealed class BankService(IStore<BankLine> lines, IBillRepository bills, IStore<CashMovement> movements, IStore<CashBox> boxes, IBillFilingService filing, CurrentMember member, ITodayProvider today, TimeProvider clock)
{
    private const int MaxLines = 5000;

    /// <summary>How far apart a payment and its bank line can be to be suggested.</summary>
    private const int NearDays = 10;

    private const int MaxSuggestions = 5;

    /// <summary>Every line with its match or suggestions, newest first.</summary>
    public async Task<BankPageDto> GetAsync(CancellationToken ct)
    {
        var all = await lines.ListAsync(ct);
        var targets = await TargetsAsync(ct);
        var matches = all.ToDictionary(l => l.Id, l => MatchOf(l, targets));
        var used = matches.Values.OfType<Target>().Select(t => t.Key).ToHashSet();
        var free = targets.Values.Where(t => t.IsFinal && !used.Contains(t.Key)).ToList();
        var byAmount = free.ToLookup(t => t.Amount);
        var rows = all.OrderByDescending(l => l.Date).ThenByDescending(l => l.Id).Select(l =>
        {
            var match = matches[l.Id];
            var state = match is not null ? "matched" : l.IgnoredReason is not null ? "ignored" : "open";
            var near = state != "open" ? [] : byAmount[l.Amount].Select(t => (Target: t, Days: Math.Abs(t.Date.DayNumber - l.Date.DayNumber))).Where(t => t.Days <= NearDays).OrderBy(t => t.Days).Take(MaxSuggestions).Select(t => t.Target.ToDto()).ToList();
            return new BankLineDto(l.Id, Day(l.Date), l.Description, l.Amount, state, match?.ToDto(), l.IgnoredReason, state == "open" ? null : l.DecidedBy, near);
        }).ToList();
        var open = rows.Where(r => r.State == "open").Select(r => r.Id).ToHashSet();
        var missing = all.Count == 0 ? [] : free.Where(t => t.Date >= all.Min(l => l.Date) && t.Date <= all.Max(l => l.Date)).OrderByDescending(t => t.Date).Select(t => t.ToDto()).ToList();
        var uploads = all.GroupBy(l => l.Upload).OrderByDescending(g => g.Key).Select(g => new BankUploadDto(g.Key, g.First().AddedBy, g.First().AddedOn, g.Count(), g.Count(l => open.Contains(l.Id)))).ToList();
        return new(rows, missing, uploads);
    }

    /// <summary>Adds a statement's lines. A line already there as often as it is in the file is skipped, so files may overlap.</summary>
    public async Task<BankUploadResult> UploadAsync(UploadBankLinesRequest r, CancellationToken ct)
    {
        if (r.Lines is not { Count: > 0 } sent) throw new DomainException("There are no lines in this file.");
        if (sent.Count > MaxLines) throw new DomainException($"Upload up to {MaxLines:N0} lines at a time.");
        var all = await lines.ListAsync(ct);
        var known = all.GroupBy(l => (l.Date, l.Description, l.Amount)).ToDictionary(g => g.Key, g => g.Count());
        var upload = all.Select(l => l.Upload).DefaultIfEmpty(0).Max() + 1;
        var (by, now, added) = (member.RequireName(), clock.GetUtcNow(), 0);
        foreach (var s in sent)
        {
            var line = new BankLine(SupplierBillService.ParseDay(s.Date, "Every line needs a date."), s.Description, s.Amount, upload, by, now);
            if (line.Date > today.Today) throw new DomainException($"A line is dated {Day(line.Date)}, which is in the future. Check the order of day and month.");
            var key = (line.Date, line.Description, line.Amount);
            if (known.GetValueOrDefault(key) is var left and > 0) { known[key] = left - 1; continue; }
            lines.Add(line);
            added++;
        }

        await lines.SaveAsync(ct);
        return new(added, sent.Count - added);
    }

    /// <summary>Deletes an upload none of whose lines were used; false when it does not exist.</summary>
    public async Task<bool> RemoveUploadAsync(int upload, CancellationToken ct)
    {
        var own = (await lines.ListAsync(ct)).Where(l => l.Upload == upload).ToList();
        if (own.Count == 0) return false;
        var targets = await TargetsAsync(ct);
        if (own.Any(l => l.IgnoredReason is not null || MatchOf(l, targets) is not null)) throw new DomainException("Some of these lines are already matched or set aside. Undo that first.");
        foreach (var line in own) lines.Remove(line);
        await lines.SaveAsync(ct);
        return true;
    }

    /// <summary>Matches a line to a payment of the same amount; false when there is no such line.</summary>
    public async Task<bool> MatchAsync(int id, MatchBankLineRequest r, CancellationToken ct)
    {
        if (await lines.FindAsync(id, ct) is not { } line) return false;
        await MatchAsync(line, (r.Kind ?? "", r.Id), needsFinal: true, ct);
        return true;
    }

    /// <summary>Notes that no bill belongs to a line; false when there is no such line.</summary>
    public async Task<bool> IgnoreAsync(int id, string? reason, CancellationToken ct)
    {
        if (await lines.FindAsync(id, ct) is not { } line) return false;
        await RequireOpenAsync(line, await TargetsAsync(ct));
        line.Ignore(reason, member.RequireName());
        await lines.SaveAsync(ct);
        return true;
    }

    /// <summary>Makes a line open again; false when there is no such line.</summary>
    public async Task<bool> ClearAsync(int id, CancellationToken ct)
    {
        if (await lines.FindAsync(id, ct) is not { } line) return false;
        line.Clear();
        await lines.SaveAsync(ct);
        return true;
    }

    /// <summary>Files a bill paid from the bank for a line, and matches the two; null when there is no such line.</summary>
    public async Task<int?> AddBillAsync(int id, BillFromBankLineRequest r, CancellationToken ct)
    {
        if (await lines.FindAsync(id, ct) is not { } line) return null;
        await RequireOpenAsync(line, await TargetsAsync(ct));
        if (line.Amount > 0) throw new DomainException("Money that came in is not a bill.");
        var (amount, category) = (-line.Amount, r.Category ?? "");
        var item = string.IsNullOrWhiteSpace(r.Item) ? r.Shop ?? "" : r.Item.Trim();
        var bill = await filing.SaveAsync(new SaveBillRequest(BillLanguage.English, r.Shop ?? "", null, null, null, null, Day(line.Date), null, null, null, null, amount, category, category, null,
            [BillItemDto.From(new BillItem(item, 1, amount))], [], Manual: true, PaidFrom: PaidFrom.BankOrCard), null, ct);
        var payment = (await bills.FindAsync(bill, ct))!.Payments[0].Id;
        await MatchAsync(line, ("payment", payment), needsFinal: false, ct);
        return bill;
    }

    /// <summary>How many lines of a month nobody decided on yet.</summary>
    public async Task<ILookup<DateOnly, BankLine>> OpenByMonthAsync(CancellationToken ct)
    {
        var targets = await TargetsAsync(ct);
        return (await lines.ListAsync(ct)).Where(l => l.IgnoredReason is null && MatchOf(l, targets) is null).ToLookup(l => MonthClosing.FirstDay(l.Date));
    }

    private async Task MatchAsync(BankLine line, (string Kind, int Id) key, bool needsFinal, CancellationToken ct)
    {
        var targets = await TargetsAsync(ct);
        await RequireOpenAsync(line, targets);
        if (targets.GetValueOrDefault(key) is not { } target || (needsFinal && !target.IsFinal)) throw new DomainException("Choose a payment from the list.");
        if (target.Amount != line.Amount) throw new DomainException("The payment and the bank line have different amounts.");
        foreach (var other in (await lines.ListAsync(ct)).Where(l => l.Id != line.Id && KeyOf(l) == key))
        {
            if (MatchOf(other, targets) is not null) throw new DomainException("That payment is already matched to another line.");
            other.Clear();
        }

        // Saved first, as two lines can't point at the same payment.
        await lines.SaveAsync(ct);
        line.Match(key.Kind == "payment" ? key.Id : null, key.Kind == "movement" ? key.Id : null, member.RequireName());
        await lines.SaveAsync(ct);
    }

    private static Task RequireOpenAsync(BankLine line, Dictionary<(string, int), Target> targets) =>
        line.IgnoredReason is null && MatchOf(line, targets) is null ? Task.CompletedTask : throw new DomainException("This line is already matched or set aside.");

    // A match counts only while the payment is still there with the same amount.
    private static Target? MatchOf(BankLine line, Dictionary<(string, int), Target> targets) => KeyOf(line) is { } key && targets.GetValueOrDefault(key) is { } t && t.Amount == line.Amount ? t : null;

    private static (string Kind, int Id)? KeyOf(BankLine line) => line.PaymentId is { } p ? ("payment", p) : line.MovementId is { } m ? ("movement", m) : null;

    // Everything recorded that went through the bank, with the amount as the bank sees it.
    private async Task<Dictionary<(string, int), Target>> TargetsAsync(CancellationToken ct)
    {
        var names = (await boxes.ListAsync(ct)).ToDictionary(b => b.Id, b => b.Name);
        var moved = await movements.ListAsync(ct);
        var undone = moved.Select(m => m.ReversesId).OfType<int>().ToHashSet();
        var payments = (await bills.GetRecordsAsync(ct)).Where(b => b.Status != BillStatus.Rejected)
            .SelectMany(b => b.Payments.Where(p => p.From == PaidFrom.BankOrCard).Select(p => new Target("payment", p.Id, p.Date, -p.Amount, p.Amount < 0 ? $"Refund from {b.Merchant}" : b.Merchant, b.Id, b.Counts)));
        var cash = moved.Where(m => m.ReversesId is null && !undone.Contains(m.Id)).Select(m => m.Kind switch
        {
            CashMovementKind.Opening or CashMovementKind.TopUp => new Target("movement", m.Id, m.Date, -m.Amount, $"Cash for {names[m.BoxId!.Value]}", null, true),
            CashMovementKind.ReturnedToBank => new Target("movement", m.Id, m.Date, -m.Amount, $"Cash returned from {names[m.BoxId!.Value]}", null, true),
            CashMovementKind.PaidBack when m.BoxId is null => new Target("movement", m.Id, m.Date, m.Amount, $"Paid back to {m.Member}", null, true),
            _ => null,
        }).OfType<Target>();
        return payments.Concat(cash).ToDictionary(t => t.Key);
    }

    private sealed record Target(string Kind, int Id, DateOnly Date, decimal Amount, string Text, int? BillId, bool IsFinal)
    {
        public (string, int) Key => (Kind, Id);

        public BankTargetDto ToDto() => new(Kind, Id, Day(Date), Amount, Text, BillId);
    }

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd");
}
