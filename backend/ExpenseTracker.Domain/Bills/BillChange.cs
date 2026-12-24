namespace ExpenseTracker.Domain.Bills;

/// <summary>One line in a bill's history; it stays when the bill is deleted for good.</summary>
public sealed class BillChange
{
    public const int MaxActionLength = 40;
    public const int MaxDetailsLength = 2000;

    private BillChange() { Action = string.Empty; }

    /// <summary>Notes what someone did to a bill; the details are cut to fit.</summary>
    public BillChange(Bill? bill, string? by, DateTimeOffset on, string action, string? details)
    {
        (Bill, By, On, Action) = (bill, by, on, action);
        Details = string.IsNullOrEmpty(details) ? null : details.Length <= MaxDetailsLength ? details : details[..(MaxDetailsLength - 1)] + "…";
    }

    public int Id { get; private set; }
    public int? BillId { get; private set; }
    public Bill? Bill { get; private set; }

    /// <summary>The member who did it; null when the app did.</summary>
    public string? By { get; private set; }

    public DateTimeOffset On { get; private set; }
    public string Action { get; private set; }
    public string? Details { get; private set; }
}
