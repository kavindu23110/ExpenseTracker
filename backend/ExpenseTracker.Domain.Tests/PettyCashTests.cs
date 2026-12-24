using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Cash;
using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Domain.Tests;

public class PettyCashTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static Bill Spend(decimal amount, PaymentSource? source, string? paidBy = null, int day = 0)
    {
        var date = Day.AddDays(day);
        var content = new BillContent(BillLanguage.English, "Shop", null, null, null, null, date, null, null, null, null, [new BillItem("Thing", 1, amount)], []);
        var bill = Bill.Create(content, "Shop", date, amount, BillCategory.Other, false, null);
        bill.SetPaidBy(paidBy);
        bill.SetPaidFrom(source);
        return bill;
    }

    private static CashMovement Move(CashMovementKind kind, decimal amount, int day = 0, string? member = null, int box = 1) => new(box, kind, amount, Day.AddDays(day), "Amal", Now, null, member);

    private static CashLedger Ledger(IReadOnlyList<CashMovement> movements, params Bill[] bills) => new(movements, [], bills);

    [Fact]
    public void The_balance_follows_the_movements_and_the_bills_that_count()
    {
        var waiting = Spend(500, new(PaidFrom.PettyCash, 1, VoucherNo: 2));
        waiting.CheckLimit(100, false);
        var deleted = Spend(70, new(PaidFrom.PettyCash, 1, VoucherNo: 3));
        deleted.Delete("Amal", Now);
        var ledger = Ledger([Move(CashMovementKind.Opening, 1000), Move(CashMovementKind.ReturnedToBank, -200), Move(CashMovementKind.Opening, 50, box: 2)],
            Spend(300, new(PaidFrom.PettyCash, 1, VoucherNo: 1)), Spend(80, new(PaidFrom.PettyCash, 1, AdvanceId: 9, VoucherNo: 4)), Spend(999, new(PaidFrom.BankOrCard)), waiting, deleted);
        Assert.Equal(500, ledger.Balance(1));
        Assert.Equal(50, ledger.Balance(2));
        Assert.Equal(80, ledger.Spent(9));
    }

    [Fact]
    public void A_refund_goes_back_into_the_box_and_lowers_the_spending()
    {
        var bill = Spend(300, new(PaidFrom.PettyCash, 1, VoucherNo: 1));
        bill.Refund(100, Day, new(PaidFrom.PettyCash, 1));
        Assert.Equal((200m, 100m, 1), (bill.Amount, bill.Refunded, bill.MainPayment!.VoucherNo));
        Assert.Equal(800, Ledger([Move(CashMovementKind.Opening, 1000)], bill).Balance(1));
        Assert.Equal(200, bill.AmountByCategory().Sum(c => c.Amount));
        Assert.Throws<DomainException>(() => bill.Refund(200.01m, Day, null));
        Assert.Throws<DomainException>(() => bill.Refund(1, Day.AddDays(-1), null));
        // Correcting the bill moves its payment by the same amount and leaves the refund alone.
        bill.Edit("Shop", Day, 250, [new BillItem("Thing", 1, 350)]);
        Assert.Equal((350m, -100m), (bill.MainPayment!.Amount, bill.Payments[1].Amount));
        // Entering the original again is still a duplicate.
        Assert.True(Spend(350, null).IsDuplicateOf(bill));
        Assert.Throws<DomainException>(() => bill.SetPaidFrom(new(PaidFrom.BankOrCard)));
    }

    [Fact]
    public void Members_get_back_their_own_money_and_what_an_advance_fell_short()
    {
        var advance = new CashAdvance(1, "Nimal", 100, Day, "Stamps", "Amal");
        advance.Settle(130, 0, Day);
        var movements = new[] { Move(CashMovementKind.PaidBack, -60, member: "Sita") };
        // New advances have no number yet, so the receipt points at number 0 here.
        var ledger = new CashLedger(movements, [advance], [Spend(200, new(PaidFrom.OwnMoney), "Sita"), Spend(130, new(PaidFrom.PettyCash, 1, AdvanceId: 0, VoucherNo: 1))]);
        Assert.Equal([new MemberOwed("Sita", 140), new MemberOwed("Nimal", 30)], ledger.Owed());
    }

    [Fact]
    public void An_advance_closes_only_when_receipts_and_change_add_up()
    {
        var advance = new CashAdvance(1, "Nimal", 100, Day, "Stamps", "Amal");
        Assert.Throws<DomainException>(() => advance.Settle(60, 30, Day));
        Assert.Throws<DomainException>(() => advance.Cancel(60));
        advance.Settle(60, 40, Day);
        Assert.Throws<DomainException>(advance.RequireOpen);
        advance.Reopen();
        advance.Cancel(0);
        Assert.False(advance.IsOpen);
        Assert.Throws<DomainException>(() => new CashAdvance(1, "Nimal", 100, Day, " ", "Amal"));
    }

    [Fact]
    public void A_count_that_differs_needs_a_reason()
    {
        Assert.Throws<DomainException>(() => new CashCount(1, 500, 480, " ", Day, "Amal", Now));
        Assert.Equal(-20, new CashCount(1, 500, 480, "Lost", Day, "Amal", Now).Difference);
        Assert.Equal(0, new CashCount(1, 500, 500, null, Day, "Amal", Now).Difference);
    }

    [Fact]
    public void A_box_changes_hands_once_the_new_holder_agrees_with_the_count()
    {
        var box = new CashBox("Front desk", "Amal", 1000, 200, 100);
        Assert.Throws<DomainException>(() => box.StartHandover("amal"));
        box.StartHandover("Nimal");
        var count = new CashCount(1, 500, 500, null, Day, "Amal", Now);
        Assert.Throws<DomainException>(() => box.ConfirmHandover("Nimal", null, 500));
        box.CountedForHandover(count);
        Assert.Throws<DomainException>(() => box.ConfirmHandover("Sita", count, 500));
        Assert.Throws<DomainException>(() => box.ConfirmHandover("Nimal", count, 450));
        box.ConfirmHandover("Nimal", count, 500);
        Assert.Equal(("Nimal", null), (box.Holder, box.HandoverTo));
    }

    [Fact]
    public void A_closed_box_gives_out_nothing()
    {
        var box = new CashBox("Front desk", "Amal", 1000, null, null);
        Assert.Equal((1, 2), (box.TakeVoucher(), box.TakeVoucher()));
        Assert.Throws<DomainException>(() => box.Close(5));
        box.Close(0);
        Assert.Throws<DomainException>(() => box.TakeVoucher());
        Assert.Throws<DomainException>(() => new CashBox("Box", "Amal", 100, null, 100));
        Assert.Throws<DomainException>(() => new CashBox("Box", "Amal", 0, null, null));
    }

    [Fact]
    public void The_report_adds_up_line_by_line()
    {
        var lines = Ledger([Move(CashMovementKind.Opening, 1000), Move(CashMovementKind.TopUp, 250, day: 2)], Spend(300, new(PaidFrom.PettyCash, 1, VoucherNo: 1), day: 1)).Lines(1, m => m.Kind.ToString());
        Assert.Equal([(1000m, 1000m), (-300m, 700m), (250m, 950m)], lines.Select(l => (l.Amount, l.Balance)));
        Assert.Equal(1, lines[1].Voucher);
        Assert.Throws<DomainException>(() => CashMovement.Transfer(1, 1, 5, Day, "Amal", Now, null));
        Assert.Throws<DomainException>(() => Move(CashMovementKind.TopUp, 5).Reverse(Day, "Amal", Now, null));
    }

    [Fact]
    public void Own_money_is_shared_unless_the_organization_pays_it_back()
    {
        var bill = Spend(200, new(PaidFrom.OwnMoney), "Amal");
        Assert.Equal((200m, 0m), (bill.SharedAmount(false), bill.SharedAmount(true)));
        Assert.All(HouseholdBalance.Compute(["Amal", "Nimal"], [bill], [], paysBack: true), b => Assert.Equal(0, b.Balance));
    }
}
