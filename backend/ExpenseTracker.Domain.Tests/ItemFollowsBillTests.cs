using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Tests;

public sealed class ItemFollowsBillTests
{
    private static Bill Make(string category, params BillItem[] items) =>
        Bill.Create(new BillContent("en", "Shop", null, null, null, null, new DateOnly(2026, 11, 1), null, null, null, null, items, []),
            "Shop", new DateOnly(2026, 11, 1), 30, category, scanned: false, fileName: null);

    [Fact]
    public void An_item_set_to_the_bill_category_follows_the_bill_when_it_moves()
    {
        var bill = Make("Dining", new BillItem("Bread", 1, 10, category: "Dining"), new BillItem("Soap", 1, 20, category: "HouseHold"));
        Assert.Null(bill.Items[0].Category);

        bill.ChangeCategory("Groceries");

        Assert.Null(bill.Items[0].Category);
        Assert.Equal("HouseHold", bill.Items[1].Category);
        Assert.Contains(("Groceries", 10m), bill.AmountByCategory());
    }

    [Fact]
    public void Moving_the_bill_to_an_item_category_makes_that_item_follow_it()
    {
        var bill = Make("Dining", new BillItem("Soap", 1, 20, category: "HouseHold"));
        bill.ChangeCategory("HouseHold");
        Assert.Null(bill.Items[0].Category);
    }
}
