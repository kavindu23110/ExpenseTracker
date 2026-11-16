using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Domain.Tests;

public class CustomChartTests
{
    private static readonly DateOnly Today = new(2026, 11, 16);

    private static Bill BillOn(string date, string shop, string category, params BillItem[] items)
    {
        var day = DateOnly.Parse(date);
        var content = new BillContent(BillLanguage.English, shop, null, null, null, null, day, null, null, null, null, items, []);
        return Bill.Create(content, shop, day, content.Total, category, false, null);
    }

    private static readonly Bill[] Bills =
    [
        BillOn("2026-09-10", "Keells", BillCategory.Groceries, new BillItem("Rice", 2, 300), new BillItem("Soap", 1, 200, category: BillCategory.Shopping)),
        BillOn("2026-11-02", "keells ", BillCategory.Groceries, new BillItem("Rice", 1, 320)),
        BillOn("2026-11-05", "Pharmacy", BillCategory.Health, new BillItem("Panadol", 2, 50)),
    ];

    [Fact]
    public void Groups_by_item_category_within_the_period()
    {
        var chart = new CustomChart("By category", "amount", "category", "last3Months", "pie", null, null, 10, "Amal");
        var points = CustomChartReport.Run(chart, Bills, Today);
        Assert.Equal([new ChartPoint("Groceries", 920), new ChartPoint("Shopping", 200), new ChartPoint("Health", 100)], points);
    }

    [Fact]
    public void Months_run_in_order_including_empty_ones()
    {
        var chart = new CustomChart("Monthly", "amount", "month", "last3Months", "line", BillCategory.Groceries, null, 10, "Amal");
        var points = CustomChartReport.Run(chart, Bills, Today);
        Assert.Equal([new ChartPoint("2026-09", 600), new ChartPoint("2026-10", 0), new ChartPoint("2026-11", 320)], points);
    }

    [Fact]
    public void Extra_groups_fold_into_other_and_bills_are_counted_once()
    {
        var chart = new CustomChart("Visits", "bills", "shop", "all", "bar", null, null, 1, "Amal");
        var points = CustomChartReport.Run(chart, Bills, Today);
        Assert.Equal([new ChartPoint("Keells", 2), new ChartPoint("Other", 1)], points);
    }

    [Fact]
    public void Quantity_needs_items()
    {
        Assert.Throws<DomainException>(() => new CustomChart("Qty", "qty", "shop", "all", "bar", null, null, 10, "Amal"));
    }
}
