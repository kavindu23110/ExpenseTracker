using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Cash;

namespace ExpenseTracker.Domain.Records;

/// <summary>One line of the accounting file; a credit is below zero. Lines with the same entry add up to zero.</summary>
public sealed record JournalLine(int Entry, DateOnly Date, string Reference, string? Category, AccountKind? Kind, string? Code, decimal Amount, string Text);

/// <summary>Turns bills and cash records into balanced debits and credits.</summary>
public static class Journal
{
    /// <summary>Every entry in date order.</summary>
    public static IReadOnlyList<JournalLine> Build(IEnumerable<Bill> bills, IReadOnlyList<CashMovement> movements, IReadOnlyList<CashAdvance> advances)
    {
        var entries = new List<(DateOnly Date, string Reference, string Text, List<(string? Category, AccountKind? Kind, string? Code, decimal Amount)> Lines)>();
        var counted = bills.Where(b => b.Counts).ToList();
        foreach (var b in counted)
        {
            var reference = $"B{b.Id}";
            var lines = Spending(b);
            var sameDay = b.Payments.Where(p => p.Date == b.Date).ToList();
            foreach (var p in sameDay) lines.Add((null, KindOf(p), null, -p.Amount));
            // What was paid on another day, or not yet, goes through what is owed to the supplier.
            var later = b.Payments.Where(p => p.Date != b.Date).ToList();
            var rest = Money.Round(b.Amount - sameDay.Sum(p => p.Amount));
            var known = b.DueOn is not null || b.Payments.Count > 0;
            lines.Add((null, known ? AccountKind.OwedToSuppliers : AccountKind.NotRecorded, null, -rest));
            entries.Add((b.Date, reference, b.Merchant, lines));
            foreach (var p in later) entries.Add((p.Date, reference, p.Amount < 0 ? $"Refund from {b.Merchant}" : $"Payment to {b.Merchant}", [(null, AccountKind.OwedToSuppliers, null, p.Amount), (null, KindOf(p), null, -p.Amount)]));
        }

        // Moving cash between boxes changes no account.
        foreach (var m in movements.Where(m => m.Kind is not (CashMovementKind.TransferIn or CashMovementKind.TransferOut)))
        {
            var other = m.Kind switch
            {
                CashMovementKind.AdvanceGiven or CashMovementKind.AdvanceReturned => AccountKind.Advances,
                CashMovementKind.PaidBack => AccountKind.OwedToMembers,
                CashMovementKind.CountDifference => AccountKind.CashDifferences,
                _ => AccountKind.Bank,
            };
            entries.Add((m.Date, $"C{m.Id}", m.Note ?? m.Member ?? "Petty cash", [(null, m.BoxId is null ? AccountKind.Bank : AccountKind.PettyCash, null, m.Amount), (null, other, null, -m.Amount)]));
        }

        foreach (var a in advances.Where(a => a.SettledOn is not null))
        {
            var over = counted.SelectMany(b => b.Payments).Where(p => p.AdvanceId == a.Id).Sum(p => p.Amount) - a.Amount;
            if (over > 0) entries.Add((a.SettledOn!.Value, $"A{a.Id}", $"{a.Member} spent more than the advance", [(null, AccountKind.Advances, null, over), (null, AccountKind.OwedToMembers, null, -over)]));
        }

        return entries.OrderBy(e => e.Date).SelectMany((e, i) => e.Lines.Where(l => l.Amount != 0).Select(l => new JournalLine(i + 1, e.Date, e.Reference, l.Category, l.Kind, l.Code, l.Amount, e.Text))).ToList();
    }

    // The bill's categories without the tax, which is taken off each in proportion, and the tax by itself.
    private static List<(string? Category, AccountKind? Kind, string? Code, decimal Amount)> Spending(Bill b)
    {
        var tax = b.Tax ?? 0;
        var parts = b.AmountByCategory().ToList();
        var lines = new List<(string?, AccountKind?, string?, decimal)>();
        var left = tax;
        for (var i = 0; i < parts.Count; i++)
        {
            var share = i == parts.Count - 1 ? left : b.Amount == 0 ? 0 : Money.Round(tax * parts[i].Amount / b.Amount);
            left -= share;
            lines.Add((parts[i].Category, null, b.AccountCode, Money.Round(parts[i].Amount - share)));
        }
        if (tax != 0) lines.Add((null, AccountKind.Tax, null, tax));
        // Items can add up to more than the bill charged; the entry still has to balance.
        var difference = Money.Round(b.Amount - lines.Sum(l => l.Item4));
        if (difference != 0) lines.Add((b.Category, null, b.AccountCode, difference));
        return lines;
    }

    private static AccountKind KindOf(BillPayment p) => p switch
    {
        { AdvanceId: not null } => AccountKind.Advances,
        { From: PaidFrom.PettyCash } => AccountKind.PettyCash,
        { From: PaidFrom.OwnMoney } => AccountKind.OwedToMembers,
        _ => AccountKind.Bank,
    };
}
