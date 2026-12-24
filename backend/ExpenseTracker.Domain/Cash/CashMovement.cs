using System.Text.Json.Serialization;
using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Cash;

/// <summary>Why cash moved, other than to pay a bill. Stored as numbers, so keep them.</summary>
[JsonConverter(typeof(CamelCaseEnum<CashMovementKind>))]
public enum CashMovementKind
{
    Opening = 1,
    TopUp = 2,
    ReturnedToBank = 3,
    TransferIn = 4,
    TransferOut = 5,
    AdvanceGiven = 6,
    AdvanceReturned = 7,
    PaidBack = 8,
    CountDifference = 9,
}

/// <summary>Money put into or taken out of a cash box. Never changed; a mistake is undone by an opposite entry.</summary>
public sealed class CashMovement
{
    public const int MaxNoteLength = 200;

    private CashMovement() { By = string.Empty; }

    /// <summary>Records a movement; the amount is above zero for money in and below for money out.</summary>
    public CashMovement(int? boxId, CashMovementKind kind, decimal amount, DateOnly date, string by, DateTimeOffset enteredOn, string? note = null, string? member = null, CashAdvance? advance = null)
    {
        if (amount == 0) throw new DomainException("The amount must be above zero.");
        (BoxId, Kind, Amount, Date, By, EnteredOn, Member, Advance, AdvanceId) = (boxId, kind, Money.Round(amount), date, by, enteredOn, member, advance, advance is { Id: > 0 } ? advance.Id : null);
        Note = CleanNote(note);
    }

    public int Id { get; private set; }

    /// <summary>The box; null for money paid back from the bank.</summary>
    public int? BoxId { get; private set; }

    public CashMovementKind Kind { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly Date { get; private set; }
    public string By { get; private set; }
    public DateTimeOffset EnteredOn { get; private set; }
    public string? Note { get; private set; }

    /// <summary>Who got the money, for advances and money paid back.</summary>
    public string? Member { get; private set; }
    public int? AdvanceId { get; private set; }
    public CashAdvance? Advance { get; private set; }

    /// <summary>The other box of a transfer.</summary>
    public int? OtherBoxId { get; private set; }

    /// <summary>The entry this one undoes.</summary>
    public int? ReversesId { get; private set; }

    /// <summary>Records both sides of moving cash between two boxes.</summary>
    public static (CashMovement Out, CashMovement In) Transfer(int from, int to, decimal amount, DateOnly date, string by, DateTimeOffset enteredOn, string? note)
    {
        if (from == to) throw new DomainException("Choose two different boxes.");
        if (amount <= 0) throw new DomainException("The amount must be above zero.");
        return (new(from, CashMovementKind.TransferOut, -amount, date, by, enteredOn, note) { OtherBoxId = to }, new(to, CashMovementKind.TransferIn, amount, date, by, enteredOn, note) { OtherBoxId = from });
    }

    /// <summary>Makes the opposite entry, with the reason.</summary>
    public CashMovement Reverse(DateOnly date, string by, DateTimeOffset enteredOn, string? reason)
    {
        if (ReversesId is not null) throw new DomainException("This entry already undoes another one.");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("Enter the reason.");
        return new(BoxId, Kind, -Amount, date, by, enteredOn, reason, Member) { AdvanceId = AdvanceId, ReversesId = Id, OtherBoxId = OtherBoxId };
    }

    /// <summary>Trims a note; blank becomes null.</summary>
    public static string? CleanNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note)) return null;
        return note.Trim().Length <= MaxNoteLength ? note.Trim() : throw new DomainException($"Use up to {MaxNoteLength} characters.");
    }
}

/// <summary>Cash given to a member before they spend it; they bring back receipts and change.</summary>
public sealed class CashAdvance
{
    private CashAdvance() { Member = By = Purpose = string.Empty; }

    /// <summary>Gives cash to a member.</summary>
    public CashAdvance(int boxId, string member, decimal amount, DateOnly date, string? purpose, string by)
    {
        if (amount <= 0) throw new DomainException("The amount must be above zero.");
        Purpose = CashMovement.CleanNote(purpose) ?? throw new DomainException("Enter what the advance is for.");
        (BoxId, Member, Amount, Date, By) = (boxId, member, Money.Round(amount), date, by);
    }

    public int Id { get; private set; }
    public int BoxId { get; private set; }
    public string Member { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly Date { get; private set; }
    public string Purpose { get; private set; }
    public string By { get; private set; }

    /// <summary>When the receipts and change were handed in; null while it is open.</summary>
    public DateOnly? SettledOn { get; private set; }

    /// <summary>True when the advance was given by mistake and undone.</summary>
    public bool IsCancelled { get; private set; }

    public bool IsOpen => SettledOn is null && !IsCancelled;

    /// <summary>Closes the advance; the change handed in has to match what is left after the receipts.</summary>
    public void Settle(decimal spent, decimal returned, DateOnly on)
    {
        RequireOpen();
        var left = Math.Max(0, Money.Round(Amount - spent));
        if (returned != left) throw new DomainException($"The receipts add up to Rs {spent:N2}, so the change should be Rs {left:N2}. Add the missing receipts first.");
        SettledOn = on;
    }

    /// <summary>Opens a settled advance again.</summary>
    public void Reopen()
    {
        if (SettledOn is null) throw new DomainException("This advance is still open.");
        SettledOn = null;
    }

    /// <summary>Undoes an advance that has no receipts.</summary>
    public void Cancel(decimal spent)
    {
        RequireOpen();
        if (spent != 0) throw new DomainException("This advance has receipts. Settle it instead.");
        IsCancelled = true;
    }

    /// <summary>Refuses once the advance is settled or cancelled.</summary>
    public void RequireOpen()
    {
        if (!IsOpen) throw new DomainException("This advance is already settled.");
    }
}

/// <summary>A count of the cash in a box, next to what should have been there.</summary>
public sealed class CashCount
{
    private CashCount() { By = string.Empty; }

    /// <summary>Records a count; a difference needs a reason.</summary>
    public CashCount(int boxId, decimal expected, decimal counted, string? reason, DateOnly date, string by, DateTimeOffset enteredOn)
    {
        if (counted < 0) throw new DomainException("The counted cash cannot be negative.");
        (BoxId, Expected, Counted, Date, By, EnteredOn) = (boxId, expected, Money.Round(counted), date, by, enteredOn);
        Reason = CashMovement.CleanNote(reason);
        if (Difference != 0 && Reason is null) throw new DomainException($"The box should hold Rs {expected:N2}. Enter the reason for the difference.");
    }

    public int Id { get; private set; }
    public int BoxId { get; private set; }
    public decimal Expected { get; private set; }
    public decimal Counted { get; private set; }
    public string? Reason { get; private set; }
    public DateOnly Date { get; private set; }
    public string By { get; private set; }
    public DateTimeOffset EnteredOn { get; private set; }

    /// <summary>Above zero for extra cash, below for a shortage.</summary>
    public decimal Difference => Money.Round(Counted - Expected);
}

/// <summary>Whether a request was decided on. Stored as numbers, so keep them.</summary>
[JsonConverter(typeof(CamelCaseEnum<TopUpStatus>))]
public enum TopUpStatus
{
    Open = 0,
    Accepted = 1,
    Refused = 2,
    Cancelled = 3,
}

/// <summary>A holder asking for more cash.</summary>
public sealed class TopUpRequest
{
    private TopUpRequest() { By = string.Empty; }

    /// <summary>Asks for an amount.</summary>
    public TopUpRequest(int boxId, decimal amount, string? note, string by, DateTimeOffset askedOn)
    {
        if (amount <= 0) throw new DomainException("The amount must be above zero.");
        (BoxId, Amount, Note, By, AskedOn) = (boxId, Money.Round(amount), CashMovement.CleanNote(note), by, askedOn);
    }

    public int Id { get; private set; }
    public int BoxId { get; private set; }
    public decimal Amount { get; private set; }
    public string? Note { get; private set; }
    public string By { get; private set; }
    public DateTimeOffset AskedOn { get; private set; }
    public TopUpStatus Status { get; private set; }
    public string? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedOn { get; private set; }
    public string? Reason { get; private set; }

    /// <summary>Set by the database with each change, so a request is decided once.</summary>
    public byte[] Version { get; private set; } = [];

    /// <summary>Accepts, refuses or takes back the request; refusing needs a reason.</summary>
    public void Decide(TopUpStatus status, string by, DateTimeOffset on, string? reason = null)
    {
        if (Status != TopUpStatus.Open) throw new DomainException("This request was already decided.");
        if (status == TopUpStatus.Refused && string.IsNullOrWhiteSpace(reason)) throw new DomainException("Enter the reason.");
        (Status, DecidedBy, DecidedOn, Reason) = (status, by, on, CashMovement.CleanNote(reason));
    }
}
