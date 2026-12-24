namespace ExpenseTracker.Domain.Records;

/// <summary>A month the owner closed. Opening it again keeps this record and its reason.</summary>
public sealed class MonthClosing
{
    public const int MaxReasonLength = 300;

    private MonthClosing() { ClosedBy = string.Empty; }

    /// <summary>Closes a month that is over.</summary>
    public MonthClosing(DateOnly month, DateOnly today, string by, DateTimeOffset on)
    {
        Month = FirstDay(month);
        if (Month >= FirstDay(today)) throw new DomainException("Only a month that is over can be closed.");
        (ClosedBy, ClosedOn) = (by, on);
    }

    public int Id { get; private set; }

    /// <summary>The first day of the month.</summary>
    public DateOnly Month { get; private set; }
    public string ClosedBy { get; private set; }
    public DateTimeOffset ClosedOn { get; private set; }
    public string? ReopenedBy { get; private set; }
    public DateTimeOffset? ReopenedOn { get; private set; }
    public string? Reason { get; private set; }

    /// <summary>The first day of a date's month.</summary>
    public static DateOnly FirstDay(DateOnly date) => new(date.Year, date.Month, 1);

    /// <summary>Opens the month again, with the reason.</summary>
    public void Reopen(string? reason, string by, DateTimeOffset on)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > MaxReasonLength) throw new DomainException($"Enter the reason, in up to {MaxReasonLength} characters.");
        (ReopenedBy, ReopenedOn, Reason) = (by, on, reason.Trim());
    }
}
