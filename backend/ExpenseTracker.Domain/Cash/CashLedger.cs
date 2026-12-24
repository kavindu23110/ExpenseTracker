using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Cash;

/// <summary>One line of a box's report. Voucher is set for spending.</summary>
public sealed record CashLine(DateOnly Date, DateTimeOffset? EnteredOn, string Text, int? Voucher, decimal Amount, decimal Balance, CashMovement? Movement, Bill? Bill);

/// <summary>What the organization owes a member who paid with their own money or overspent an advance.</summary>
public sealed record MemberOwed(string Member, decimal Amount);

/// <summary>Works out balances from the movements and the bills that count, so they can never disagree with the records.</summary>
public sealed class CashLedger(IReadOnlyList<CashMovement> movements, IReadOnlyList<CashAdvance> advances, IEnumerable<Bill> bills)
{
    private readonly List<(Bill Bill, BillPayment Payment)> payments = bills.Where(b => b.Counts).SelectMany(b => b.Payments.Select(p => (b, p))).ToList();

    /// <summary>The cash that should be in a box.</summary>
    public decimal Balance(int boxId, int? exceptBill = null) => Money.Round(
        movements.Where(m => m.BoxId == boxId).Sum(m => m.Amount)
        - payments.Where(p => LeavesBox(p.Payment, boxId) && p.Bill.Id != exceptBill).Sum(p => p.Payment.Amount));

    /// <summary>What was spent from an advance.</summary>
    public decimal Spent(int advanceId) => Money.Round(payments.Where(p => p.Payment.AdvanceId == advanceId).Sum(p => p.Payment.Amount));

    /// <summary>What each member still has to get back, largest first.</summary>
    public IReadOnlyList<MemberOwed> Owed()
    {
        var own = payments.Where(p => p.Payment.From == PaidFrom.OwnMoney && p.Bill.PaidBy is not null).Select(p => (Member: p.Bill.PaidBy!, p.Payment.Amount));
        var overspent = advances.Where(a => a.SettledOn is not null).Select(a => (a.Member, Amount: Math.Max(0, Spent(a.Id) - a.Amount)));
        // Money paid back is recorded as money out, so it is below zero.
        var paidBack = movements.Where(m => m.Kind == CashMovementKind.PaidBack).Select(m => (Member: m.Member!, m.Amount));
        return own.Concat(overspent).Concat(paidBack).GroupBy(x => x.Member, StringComparer.OrdinalIgnoreCase)
            .Select(g => new MemberOwed(g.Key, Money.Round(g.Sum(x => x.Amount)))).Where(o => o.Amount != 0).OrderByDescending(o => o.Amount).ThenBy(o => o.Member).ToList();
    }

    /// <summary>Everything that moved a box's cash, in order, each with the balance after it.</summary>
    public IReadOnlyList<CashLine> Lines(int boxId, Func<CashMovement, string> describe)
    {
        var balance = 0m;
        return movements.Where(m => m.BoxId == boxId).Select(m => (m.Date, EnteredOn: (DateTimeOffset?)m.EnteredOn, Text: describe(m), Voucher: (int?)null, m.Amount, Movement: (CashMovement?)m, Bill: (Bill?)null))
            .Concat(payments.Where(p => LeavesBox(p.Payment, boxId)).Select(p => (p.Payment.Date, p.Bill.EnteredOn, Text: p.Payment.Amount < 0 ? $"Refund from {p.Bill.Merchant}" : p.Bill.Merchant, Voucher: p.Payment.VoucherNo, Amount: -p.Payment.Amount, Movement: (CashMovement?)null, Bill: (Bill?)p.Bill)))
            .OrderBy(l => l.Date).ThenBy(l => l.EnteredOn)
            .Select(l => new CashLine(l.Date, l.EnteredOn, l.Text, l.Voucher, l.Amount, balance = Money.Round(balance + l.Amount), l.Movement, l.Bill)).ToList();
    }

    // An advance already took its money out of the box, so its receipts don't take it again.
    private static bool LeavesBox(BillPayment p, int boxId) => p.CashBoxId == boxId && p.AdvanceId is null;
}
