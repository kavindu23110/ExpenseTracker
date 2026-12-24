using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;

namespace ExpenseTracker.Domain.Tests;

public class OrganizationBillTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

    private static Bill BillOf(decimal amount, string? paidBy = null)
    {
        var content = new BillContent(BillLanguage.English, "Shop", null, null, null, null, Day, null, null, null, null, [new BillItem("Thing", 1, amount)], []);
        var bill = Bill.Create(content, "Shop", Day, amount, BillCategory.Other, false, null);
        bill.SetPaidBy(paidBy);
        return bill;
    }

    private static void ChangeTo(Bill bill, decimal amount) => bill.Edit("Shop", Day, amount, [new BillItem("Thing", 1, amount)]);

    [Theory]
    [InlineData(100, null, false, BillStatus.Counted)]
    [InlineData(100, 100, false, BillStatus.Counted)]
    [InlineData(100.01, 100, false, BillStatus.Waiting)]
    [InlineData(500, 100, true, BillStatus.Counted)]
    [InlineData(1, 0, false, BillStatus.Waiting)]
    public void Only_a_bill_above_the_limit_waits(double amount, int? limit, bool trusted, BillStatus expected)
    {
        var bill = BillOf((decimal)amount);
        bill.CheckLimit(limit, trusted);
        Assert.Equal(expected, bill.Status);
        Assert.Equal(expected == BillStatus.Counted, bill.Counts);
    }

    [Fact]
    public void Raising_an_approved_bill_needs_approval_again()
    {
        var bill = BillOf(500);
        bill.CheckLimit(100, false);
        bill.Approve("Owner", Now);
        ChangeTo(bill, 400);
        bill.RecheckLimit(100, false, 500);
        Assert.Equal(BillStatus.Counted, bill.Status);
        ChangeTo(bill, 450);
        bill.RecheckLimit(100, false, 400);
        Assert.Equal(BillStatus.Waiting, bill.Status);
        Assert.Null(bill.DecidedBy);
        ChangeTo(bill, 90);
        bill.RecheckLimit(100, false, 450);
        Assert.True(bill.Counts);
    }

    [Fact]
    public void A_rejected_bill_never_counts_until_it_is_approved_again()
    {
        var bill = BillOf(500);
        bill.CheckLimit(100, false);
        Assert.Throws<DomainException>(() => bill.Reject("Owner", Now, " "));
        bill.Reject("Owner", Now, "No receipt");
        Assert.False(bill.Counts);
        Assert.Throws<DomainException>(() => bill.Approve("Owner", Now));
        // Lowering it below the limit does not get around the decision.
        ChangeTo(bill, 50);
        bill.RecheckLimit(100, true, 500);
        Assert.Equal(BillStatus.Waiting, bill.Status);
        bill.Delete("Owner", Now);
        Assert.Throws<DomainException>(() => bill.Approve("Owner", Now));
        bill.Restore();
        bill.Approve("Owner", Now);
        Assert.True(bill.Counts);
    }

    [Fact]
    public void A_payment_for_the_whole_bill_follows_it()
    {
        var bill = BillOf(500);
        Assert.Null(bill.PaidFrom);
        bill.SetPaidFrom(new PaymentSource(PaidFrom.BankOrCard));
        bill.Edit("Shop", Day.AddDays(1), 600, [new BillItem("Thing", 1, 600)]);
        Assert.Equal((600, Day.AddDays(1), PaidFrom.BankOrCard), (bill.Payments[0].Amount, bill.Payments[0].Date, bill.PaidFrom));
        bill.SetPaidFrom(null);
        Assert.Empty(bill.Payments);
    }

    [Fact]
    public void The_organizations_money_is_not_shared_between_members()
    {
        var bank = BillOf(900, "Amal");
        bank.SetPaidFrom(new PaymentSource(PaidFrom.BankOrCard));
        var own = BillOf(300, "Amal");
        own.SetPaidFrom(new PaymentSource(PaidFrom.OwnMoney));
        var balances = HouseholdBalance.Compute(["Amal", "Nimal"], [bank, own, BillOf(100, "Nimal")], []);
        Assert.Equal([100m, -100m], balances.Select(b => b.Balance));
    }

    [Fact]
    public void An_accountant_sees_records_without_changing_them()
    {
        var user = new AppUser("Amal", "x", isOwner: false);
        user.ChangeRole(MemberRole.Accountant);
        Assert.Equal((AccessLevel.View, AccessLevel.View, AccessLevel.Edit), (user.AccessTo(AppArea.Expenses), user.AccessTo(AppArea.Budgets), user.AccessTo(AppArea.Shopping)));
        Assert.False(user.CanApprove);
        user.ChangeAccess(AccessLevel.None, AccessLevel.None, AccessLevel.None);
        Assert.Equal((AccessLevel.View, AccessLevel.None), (user.AccessTo(AppArea.Expenses), user.AccessTo(AppArea.Budgets)));
        user.ChangeRole(MemberRole.Approver);
        Assert.Equal(AccessLevel.View, user.AccessTo(AppArea.Expenses));
        Assert.True(user.CanApprove);
        Assert.Throws<DomainException>(() => new AppUser("Owner", "x", isOwner: true).ChangeRole(MemberRole.Approver));
    }

    [Fact]
    public void Parts_have_names()
    {
        Assert.Equal(["pettyCash", "monthClosing"], OrganizationParts.Of(OrganizationParts.Parse(["monthClosing", "pettyCash"])));
        Assert.Throws<DomainException>(() => OrganizationParts.Parse(["everything"]));
    }
}
