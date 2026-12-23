using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Household;

/// <summary>A chart a household member designed: what to measure, how to group it, over which period.</summary>
public sealed class CustomChart
{
    public static readonly IReadOnlyList<string> Measures = ["amount", "bills", "qty"];
    public static readonly IReadOnlyList<string> Groupings = ["category", "shop", "item", "month", "paidBy"];
    public static readonly IReadOnlyList<string> Periods = ["thisMonth", "lastMonth", "last3Months", "last6Months", "last12Months", "thisYear", "all"];
    public static readonly IReadOnlyList<string> Types = ["bar", "pie", "line", "table"];
    public const int MaxTitleLength = 80;
    public const int MaxTop = 25;

    private CustomChart() { Title = Measure = GroupBy = Period = ChartType = CreatedBy = string.Empty; }

    /// <summary>Creates a validated chart.</summary>
    public CustomChart(string title, string measure, string groupBy, string period, string chartType, string? category, string? shop, int top, string createdBy)
    {
        CreatedBy = createdBy;
        Change(title, measure, groupBy, period, chartType, category, shop, top);
    }

    public int Id { get; private set; }
    public string Title { get; private set; }
    public string Measure { get; private set; }
    public string GroupBy { get; private set; }
    public string Period { get; private set; }
    public string ChartType { get; private set; }

    /// <summary>Only items in this category; null for all.</summary>
    public string? Category { get; private set; }

    /// <summary>Only bills from this shop; null for all.</summary>
    public string? Shop { get; private set; }

    /// <summary>How many groups to show; the rest are added up as Other.</summary>
    public int Top { get; private set; }

    public string CreatedBy { get; private set; }

    /// <summary>Follows its shop when that is merged into another.</summary>
    public void FollowShop(string into) => Shop = into;

    /// <summary>Changes the design, checking every choice.</summary>
    public void Change(string title, string measure, string groupBy, string period, string chartType, string? category, string? shop, int top)
    {
        var name = title?.Trim() ?? "";
        if (name.Length is 0 or > MaxTitleLength) throw new DomainException($"Give the chart a title of up to {MaxTitleLength} characters.");
        if (!Measures.Contains(measure)) throw new DomainException("Choose what to measure.");
        if (!Groupings.Contains(groupBy)) throw new DomainException("Choose how to group the chart.");
        if (!Periods.Contains(period)) throw new DomainException("Choose a period.");
        if (!Types.Contains(chartType)) throw new DomainException("Choose a chart type.");
        if (measure == "qty" && groupBy != "item") throw new DomainException("Quantity only makes sense grouped by item.");
        if (top is < 1 or > MaxTop) throw new DomainException($"Show from 1 to {MaxTop} groups.");
        var cat = string.IsNullOrWhiteSpace(category) ? null : category.Trim();
        if (cat is not null && !BillCategory.IsValid(cat)) throw new DomainException("Choose a valid category.");
        var store = string.IsNullOrWhiteSpace(shop) ? null : shop.Trim();
        if (store is { Length: > 200 }) throw new DomainException("The shop name is too long.");
        Title = name;
        Measure = measure;
        GroupBy = groupBy;
        Period = period;
        ChartType = chartType;
        Category = cat;
        Shop = store;
        Top = top;
    }
}
