using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Organizations;

namespace ExpenseTracker.Domain.Records;

/// <summary>One line of an uploaded bank statement; the amount is below zero for money that left the bank.</summary>
public sealed class BankLine
{
    public const int MaxDescriptionLength = 300;
    public const int MaxReasonLength = 200;

    private BankLine() { Description = AddedBy = string.Empty; }

    /// <summary>Creates a validated line; upload numbers the statement it came from.</summary>
    public BankLine(DateOnly date, string? description, decimal amount, int upload, string addedBy, DateTimeOffset addedOn)
    {
        var text = CleanDescription(description);
        if (Money.Round(amount) == 0) throw new DomainException("A line needs an amount.");
        (Date, Description, Amount, Upload, AddedBy, AddedOn) = (date, text, Money.Round(amount), upload, addedBy, addedOn);
    }

    public int Id { get; private set; }
    public DateOnly Date { get; private set; }
    public string Description { get; private set; }
    public decimal Amount { get; private set; }
    public int Upload { get; private set; }
    public string AddedBy { get; private set; }
    public DateTimeOffset AddedOn { get; private set; }

    /// <summary>The bill payment or cash movement a person matched it to.</summary>
    public int? PaymentId { get; private set; }
    public int? MovementId { get; private set; }

    /// <summary>Why no bill belongs to it.</summary>
    public string? IgnoredReason { get; private set; }

    /// <summary>Who matched it or set it aside.</summary>
    public string? DecidedBy { get; private set; }

    /// <summary>One spaced and cut text, so the same line is recognised in the next upload.</summary>
    public static string CleanDescription(string? text)
    {
        var clean = string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length > MaxDescriptionLength ? clean[..MaxDescriptionLength].TrimEnd() : clean;
    }

    /// <summary>Matches it to a bill payment or a cash movement.</summary>
    public void Match(int? paymentId, int? movementId, string by) => (PaymentId, MovementId, IgnoredReason, DecidedBy) = (paymentId, movementId, null, by);

    /// <summary>Notes that no bill belongs to it.</summary>
    public void Ignore(string? reason, string by) =>
        (PaymentId, MovementId, IgnoredReason, DecidedBy) = (null, null, OrganizationSettings.Clean(reason, MaxReasonLength, "reason") ?? throw new DomainException("Enter the reason."), by);

    /// <summary>Makes it open again.</summary>
    public void Clear() => (PaymentId, MovementId, IgnoredReason, DecidedBy) = (null, null, null, null);
}
