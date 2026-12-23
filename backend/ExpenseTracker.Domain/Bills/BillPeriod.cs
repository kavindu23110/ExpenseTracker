using System.Globalization;

namespace ExpenseTracker.Domain.Bills;

/// <summary>A named date window: one relative to today, or dates the user chose.</summary>
public sealed record BillPeriod(string Key, string Label, DateOnly? From, DateOnly? To)
{
    public const string AllKey = "all";
    public const string CustomKey = "custom";

    /// <summary>The periods offered to the user for a given day.</summary>
    public static IReadOnlyList<BillPeriod> ForToday(DateOnly today)
    {
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var lastMonth = monthStart.AddMonths(-1);
        return
        [
            new(AllKey, "All time", null, null),
            new("month", monthStart.ToString("MMMM yyyy", CultureInfo.InvariantCulture), monthStart, null),
            new("week", "Last 7 days", today.AddDays(-6), null),
            new("lastMonth", lastMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture), lastMonth, monthStart.AddDays(-1)),
            new(CustomKey, "Custom dates", null, null),
        ];
    }

    /// <summary>A period between two chosen days, both included; a missing day means no limit, and the order does not matter.</summary>
    public static BillPeriod Custom(DateOnly? from, DateOnly? to)
    {
        if (from > to) (from, to) = (to, from);
        var label = (from, to) switch
        {
            (null, null) => "All time",
            ({ } start, null) => $"From {Day(start)}",
            (null, { } end) => $"Until {Day(end)}",
            ({ } start, { } end) => start == end ? Day(start) : $"{Day(start)} – {Day(end)}",
        };
        return new(CustomKey, label, from, to);
    }

    private static string Day(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>True when the date falls inside the period.</summary>
    public bool Contains(DateOnly date) => (From is null || date >= From) && (To is null || date <= To);
}
