using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Cash;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Records;

namespace ExpenseTracker.Domain.Tests;

public class BillRecordTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);
    private static readonly PaymentSource Bank = new(PaidFrom.BankOrCard);

    private static Bill New(decimal amount, BillExtras? extras = null, string? paidBy = null, params BillItem[] items)
    {
        var content = new BillContent(BillLanguage.English, "Supplier", null, null, null, null, Day, null, null, null, null, items.Length > 0 ? items : [new BillItem("Thing", 1, amount)], []);
        var bill = Bill.Create(content, "Supplier", Day, amount, BillCategory.Other, false, null);
        bill.SetPaidBy(paidBy);
        if (extras is not null) bill.SetExtras(extras);
        return bill;
    }

    [Fact]
    public void A_supplier_bill_is_paid_in_parts()
    {
        var bill = New(1000, new(DueOn: Day.AddDays(30), Tax: 100), "Amal");
        Assert.Equal((1000m, 0m), (bill.Unpaid, bill.SharedAmount(false)));
        bill.Pay(400, Day.AddDays(5), Bank);
        Assert.Throws<DomainException>(() => bill.Pay(600.01m, Day, Bank));
        Assert.Throws<DomainException>(() => bill.Pay(1, Day, new(PaidFrom.OwnMoney)));
        bill.Credit(100, Day.AddDays(6), "CN-1");
        Assert.Equal((500m, 900m, 90m), (bill.Unpaid, bill.Amount, bill.Tax));
        // Changing the total keeps the payments; it can't go under what was paid.
        bill.Edit("Supplier", Day, 800, [new BillItem("Thing", 1, 900)]);
        Assert.Equal((400m, 400m), (bill.Unpaid, bill.Payments[0].Amount));
        Assert.Throws<DomainException>(() => bill.Edit("Supplier", Day, 399, [new BillItem("Thing", 1, 399)]));
        bill.Pay(400, Day.AddDays(9), new(PaidFrom.PettyCash, 1, VoucherNo: 4));
        Assert.Equal(0, bill.Unpaid);
        Assert.Throws<DomainException>(() => bill.Credit(1, Day.AddDays(9), null));
        // A refund lowers the spending and what was paid by the same amount.
        bill.Refund(50, Day.AddDays(10), Bank);
        Assert.Equal((0m, 750m), (bill.Unpaid, bill.Amount));
        Assert.Throws<DomainException>(() => bill.SetExtras(new()));
    }

    [Fact]
    public void A_waiting_bill_cannot_be_paid()
    {
        var bill = New(1000, new(DueOn: Day));
        bill.CheckLimit(500, false);
        Assert.Throws<DomainException>(() => bill.Pay(1, Day, Bank));
        Assert.Throws<DomainException>(() => New(5).Pay(1, Day, Bank));
    }

    [Fact]
    public void A_paid_bill_can_become_unpaid_and_back()
    {
        var bill = New(100);
        bill.SetPaidFrom(Bank);
        bill.SetExtras(new(DueOn: Day));
        Assert.Equal((100m, 0), (bill.Unpaid, bill.Payments.Count));
        bill.SetExtras(new());
        bill.SetPaidFrom(Bank);
        Assert.Equal((0m, 100m), (bill.Unpaid, bill.MainPayment!.Amount));
    }

    [Theory]
    [InlineData(-1, null, null)]
    [InlineData(101, null, null)]
    [InlineData(5, "US", 300)]
    [InlineData(5, "LKR", 1)]
    [InlineData(5, "USD", 0)]
    public void Wrong_tax_or_currency_is_refused(int tax, string? currency, int? rate) =>
        Assert.Throws<DomainException>(() => New(100, new(Tax: tax, Currency: currency, ForeignAmount: 1, Rate: rate)));

    [Fact]
    public void Renewals_keep_their_day_through_short_months()
    {
        SubscriptionTerms Terms(RenewalCycle cycle, DateOnly on) => new("Mail", "Google", BillCategory.Other, 10, "usd", 300, cycle, on, 7, null, 5, null, true);
        var monthly = new Subscription(Terms(RenewalCycle.Monthly, new(2027, 1, 31)));
        Assert.Equal((3000m, new DateOnly(2027, 1, 24)), (monthly.CostInRupees, monthly.CancelBy));
        var dates = Enumerable.Range(0, 4).Select(_ => monthly.Renew()).ToList();
        Assert.Equal([new(2027, 1, 31), new(2027, 2, 28), new(2027, 3, 31), new(2027, 4, 30)], dates);
        // Changing the price in February doesn't move the 31st to the 28th.
        var other = new Subscription(Terms(RenewalCycle.Monthly, new(2027, 1, 31)));
        other.Renew();
        other.Change(Terms(RenewalCycle.Monthly, other.RenewsOn) with { Cost = 12 });
        other.Renew();
        Assert.Equal(new DateOnly(2027, 3, 31), other.RenewsOn);
        var yearly = new Subscription(Terms(RenewalCycle.Yearly, new(2028, 2, 29)));
        yearly.Renew();
        Assert.Equal((new DateOnly(2029, 2, 28), 250m), (yearly.RenewsOn, yearly.MonthlyCost));
        yearly.Cancel(Day);
        Assert.Throws<DomainException>(() => yearly.Cancel(Day));
        yearly.Resume(new(2031, 5, 1));
        Assert.Equal(new DateOnly(2032, 2, 29), yearly.RenewsOn);
    }

    [Fact]
    public void Projects_count_the_month_or_everything()
    {
        var project = new Project("Shop front", 1000, true);
        var old = New(300, new(ProjectId: 0));
        old.Edit("Supplier", Day.AddMonths(-1), 300, [new BillItem("Thing", 1, 300)]);
        Bill[] bills = [New(200, new(ProjectId: 0)), old, New(50)];
        Assert.Equal(200, project.Spent(bills, Day));
        project.Change("Shop front", 1000, false, true);
        Assert.Equal(500, project.Spent(bills, Day));
    }

    [Fact]
    public void Every_accounting_entry_balances()
    {
        var split = New(1000, new(Tax: 99.99m), null, new BillItem("A", 1, 333.33m, category: BillCategory.Groceries), new BillItem("B", 1, 666.67m));
        split.SetPaidFrom(new(PaidFrom.PettyCash, 1, VoucherNo: 1));
        split.Refund(10, Day.AddDays(3), Bank);
        var supplier = New(500, new(DueOn: Day.AddDays(20)));
        supplier.Pay(200, Day.AddDays(2), Bank);
        supplier.Credit(50, Day.AddDays(2), null);
        var waiting = New(9999);
        waiting.CheckLimit(1, false);
        var advance = new CashAdvance(1, "Nimal", 100, Day, "Stamps", "Amal");
        advance.Settle(130, 0, Day);
        var receipt = New(130);
        receipt.SetPaidFrom(new(PaidFrom.PettyCash, 1, 0, 2));
        CashMovement Move(CashMovementKind kind, decimal amount, int? box = 1) => new(box, kind, amount, Day, "Amal", default, null, "Nimal");
        var lines = Journal.Build([split, supplier, waiting, receipt, New(70)],
            [Move(CashMovementKind.Opening, 5000), Move(CashMovementKind.AdvanceGiven, -100), Move(CashMovementKind.CountDifference, -5), Move(CashMovementKind.PaidBack, -30, null)], [advance]);
        Assert.All(lines.GroupBy(l => l.Entry), e => Assert.Equal(0, e.Sum(l => l.Amount)));
        decimal Total(AccountKind kind) => lines.Where(l => l.Kind == kind).Sum(l => l.Amount);
        Assert.Equal(0, Total(AccountKind.Advances));
        Assert.Equal(0, Total(AccountKind.OwedToMembers));
        Assert.Equal(-250, Total(AccountKind.OwedToSuppliers));
        Assert.Equal(-70, Total(AccountKind.NotRecorded));
        Assert.Equal(5000 - 100 - 5 - 1000, Total(AccountKind.PettyCash));
        Assert.Equal(990 + 450 + 130 + 70, lines.Where(l => l.Category is not null || l.Kind == AccountKind.Tax).Sum(l => l.Amount));
    }
}
