namespace ExpenseTracker.Domain.Records;

/// <summary>An extra file kept with a bill or a subscription.</summary>
public sealed class Attachment
{
    public const int MaxPerRecord = 5;
    public const int MaxNameLength = 200;

    private Attachment() { FileName = ContentType = string.Empty; Data = []; }

    /// <summary>Holds a file whose type has been checked.</summary>
    public Attachment(int? billId, int? subscriptionId, string fileName, string contentType, byte[] data, string? by, DateTimeOffset on)
    {
        if (billId is null == subscriptionId is null) throw new ArgumentException("A file belongs to a bill or a subscription.");
        fileName = string.IsNullOrWhiteSpace(fileName) ? "File" : fileName.Trim();
        (BillId, SubscriptionId, FileName, ContentType, Data, By, On) = (billId, subscriptionId, fileName[^Math.Min(fileName.Length, MaxNameLength)..], contentType, data, by, on);
    }

    public int Id { get; private set; }
    public int? BillId { get; private set; }
    public int? SubscriptionId { get; private set; }
    public string FileName { get; private set; }
    public string ContentType { get; private set; }
    public byte[] Data { get; private set; }
    public string? By { get; private set; }
    public DateTimeOffset On { get; private set; }
}
