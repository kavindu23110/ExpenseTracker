using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Domain.Tests;

public class RecurringBillEditTests
{
    private static readonly DateOnly December = new(2026, 12, 24);

    private static DateOnly Month(int month, int year = 2027) => new(year, month, 1);

    private static RecurringTerms Terms(decimal amount) => new(amount, 5, BillCategory.Utilities);

    private static RecurringBill Bill() => new("Rent", 100, 5, BillCategory.Utilities);

    [Fact]
    public void A_change_applies_only_to_its_months()
    {
        var bill = Bill();

        bill.Change(Terms(150), Month(2), Month(4));

        Assert.Equal([100, 150, 150, 100], new[] { Month(1), Month(2), new DateOnly(2027, 4, 30), Month(5) }.Select(m => bill.TermsOn(m).Amount));
        Assert.Equal([(Month(2), 150m), (Month(5), 100m)], bill.UpcomingChanges(December).Select(u => (u.Month, u.Terms.Amount)));
    }

    [Fact]
    public void A_change_without_an_end_lasts()
    {
        var bill = Bill();

        bill.Change(new RecurringTerms(120, 31, BillCategory.Other), Month(12, 2026), null);

        Assert.Equal(new DateOnly(2027, 2, 28), bill.DueDate(Month(2)));
        Assert.Equal(BillCategory.Other, bill.TermsOn(Month(1, 2030)).Category);
        Assert.Empty(bill.UpcomingChanges(December));
    }

    [Fact]
    public void A_later_change_replaces_only_the_months_it_covers()
    {
        var bill = Bill();
        bill.Change(Terms(200), Month(1), null);

        bill.Change(Terms(300), Month(3), Month(4));

        Assert.Equal([200, 300, 300, 200], new[] { Month(2), Month(3), Month(4), Month(5) }.Select(m => bill.TermsOn(m).Amount));
        Assert.All(Enumerable.Range(1, 12), m => Assert.True(bill.Changes.Count(c => c.Covers(Month(m))) <= 1));
    }

    [Fact]
    public void Rejects_a_period_that_ends_before_it_starts() =>
        Assert.Throws<DomainException>(() => Bill().Change(Terms(1), Month(3), Month(2)));

    [Fact]
    public void Correcting_a_logged_expense_keeps_its_shop_and_date()
    {
        var logged = ExpenseTracker.Domain.Bills.Bill.Create(new BillContent(BillLanguage.English, "Rent", null, null, null, null, December, null, null, null, null, [new BillItem("Rent", 1, 100)], []), "Rent", December, 100, BillCategory.Utilities, false, null);
        logged.LinkRecurring(7);

        logged.CorrectAmount(130);

        Assert.True(logged.IsPlainPayment);
        Assert.Equal(("Rent", December, 130m, 130m, 7), (logged.Merchant, logged.Date, logged.Amount, logged.Subtotal, logged.RecurringBillId));
    }
}
