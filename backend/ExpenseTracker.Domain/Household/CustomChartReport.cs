using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Household;

/// <summary>One bar, slice or point of a custom chart.</summary>
public sealed record ChartPoint(string Label, decimal Value);

/// <summary>Works out a custom chart's numbers from the bills.</summary>
public static class CustomChartReport
{
    public const string OtherLabel = "Other";
    public const string NotRecorded = "Not recorded";

    private sealed record Line(Bill Bill, string Category, string? Item, string? ItemKey, decimal Qty, decimal Amount);

    /// <summary>The first and last day the period covers; null for all time.</summary>
    public static (DateOnly? From, DateOnly To) Range(string period, DateOnly today)
    {
        var month = new DateOnly(today.Year, today.Month, 1);
        return period switch
        {
            "thisMonth" => (month, today),
            "lastMonth" => (month.AddMonths(-1), month.AddDays(-1)),
            "last3Months" => (month.AddMonths(-2), today),
            "last6Months" => (month.AddMonths(-5), today),
            "last12Months" => (month.AddMonths(-11), today),
            "thisYear" => (new DateOnly(today.Year, 1, 1), today),
            _ => (null, today),
        };
    }

    /// <summary>The chart's points; months run in order, other groups largest first with the rest as Other.</summary>
    public static IReadOnlyList<ChartPoint> Run(CustomChart chart, IEnumerable<Bill> bills, DateOnly today)
    {
        var (from, to) = Range(chart.Period, today);
        var chosen = bills.Where(b => (from is null || b.Date >= from) && b.Date <= to
            && (chart.Shop is null || string.Equals(b.Merchant.Trim(), chart.Shop, StringComparison.OrdinalIgnoreCase)));
        var lines = chosen.SelectMany(Lines)
            .Where(l => chart.Category is null || l.Category == chart.Category)
            .Where(l => chart.GroupBy != "item" && chart.Measure != "qty" || l.Item is not null)
            .ToList();

        var groups = lines.GroupBy(l => Key(chart.GroupBy, l))
            .Select(g => (Key: g.Key, Label: LabelOf(chart.GroupBy, g), Value: Measure(chart.Measure, g)))
            .ToList();

        if (chart.GroupBy == "month")
            return FillMonths(groups.ToDictionary(g => g.Key, g => g.Value), from ?? (lines.Count == 0 ? new DateOnly(today.Year, today.Month, 1) : lines.Min(l => l.Bill.Date)), to);

        var ordered = groups.OrderByDescending(g => g.Value).ThenBy(g => g.Label).ToList();
        var points = ordered.Take(chart.Top).Select(g => new ChartPoint(g.Label, g.Value)).ToList();
        if (ordered.Count > chart.Top)
        {
            // Bills are counted once each, so Other is recounted rather than summed.
            var rest = ordered.Skip(chart.Top).Select(g => g.Key).ToHashSet();
            var restLines = lines.Where(l => rest.Contains(Key(chart.GroupBy, l))).ToList();
            points.Add(new ChartPoint(OtherLabel, Measure(chart.Measure, restLines)));
        }
        return points;
    }

    private static IEnumerable<Line> Lines(Bill bill)
    {
        foreach (var i in bill.Items) yield return new Line(bill, i.Category ?? bill.Category, i.NameSi ?? i.Name, ItemTotals.KeyOf(i), i.Qty, i.LineAmount);
        foreach (var c in bill.Charges) yield return new Line(bill, bill.Category, null, null, 0, c.Amount);
    }

    private static string Key(string groupBy, Line l) => groupBy switch
    {
        "category" => l.Category,
        "shop" => l.Bill.Merchant.Trim().ToLowerInvariant(),
        "item" => l.ItemKey ?? "",
        "month" => l.Bill.Date.ToString("yyyy-MM"),
        _ => l.Bill.PaidBy ?? NotRecorded,
    };

    private static string LabelOf(string groupBy, IEnumerable<Line> lines) => groupBy switch
    {
        // Show the most used spelling of a shop or item.
        "shop" => lines.GroupBy(l => l.Bill.Merchant.Trim()).OrderByDescending(g => g.Count()).First().Key,
        "item" => lines.GroupBy(l => l.Item!).OrderByDescending(g => g.Count()).First().Key,
        _ => Key(groupBy, lines.First()),
    };

    private static decimal Measure(string measure, IEnumerable<Line> lines) => measure switch
    {
        "bills" => lines.Select(l => l.Bill).Distinct().Count(),
        "qty" => lines.Sum(l => l.Qty),
        _ => Money.Round(lines.Sum(l => l.Amount)),
    };

    private static List<ChartPoint> FillMonths(Dictionary<string, decimal> values, DateOnly from, DateOnly to)
    {
        var points = new List<ChartPoint>();
        for (var m = new DateOnly(from.Year, from.Month, 1); m <= to; m = m.AddMonths(1))
        {
            var key = m.ToString("yyyy-MM");
            points.Add(new ChartPoint(key, values.GetValueOrDefault(key)));
        }
        return points;
    }
}
