using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Cash;

/// <summary>A box of petty cash and the member who looks after it. Its balance is always worked out, never stored.</summary>
public sealed class CashBox
{
    public const int MaxNameLength = 50;

    private CashBox() { Name = Holder = string.Empty; }

    /// <summary>Opens an empty box.</summary>
    public CashBox(string? name, string holder, decimal fixedAmount, decimal? approvalLimit, decimal? lowAt)
    {
        (Name, Holder) = (string.Empty, holder);
        Change(name, fixedAmount, approvalLimit, lowAt);
    }

    public int Id { get; private set; }
    public string Name { get; private set; }
    public string Holder { get; private set; }

    /// <summary>What the box is topped up to.</summary>
    public decimal FixedAmount { get; private set; }

    /// <summary>Spending above this waits for approval; null for no limit.</summary>
    public decimal? ApprovalLimit { get; private set; }

    /// <summary>A balance at or below this gets a warning; null for none.</summary>
    public decimal? LowAt { get; private set; }

    public bool IsClosed { get; private set; }

    /// <summary>The number the next voucher gets; numbers are never used twice.</summary>
    public int NextVoucher { get; private set; } = 1;

    /// <summary>The member taking over; null when nobody is.</summary>
    public string? HandoverTo { get; private set; }

    /// <summary>The count made for the handover; null until there is one.</summary>
    public int? HandoverCountId { get; private set; }
    public CashCount? HandoverCount { get; private set; }

    /// <summary>Goes up with everything that can take money out, so two changes at once can't both use the same cash.</summary>
    public int Uses { get; private set; }

    /// <summary>Set by the database with each change.</summary>
    public byte[] Version { get; private set; } = [];

    /// <summary>Changes the box's name and amounts.</summary>
    public void Change(string? name, decimal fixedAmount, decimal? approvalLimit, decimal? lowAt)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength) throw new DomainException($"Enter a name for the box, up to {MaxNameLength} characters.");
        if (fixedAmount <= 0) throw new DomainException("The fixed amount must be above zero.");
        if (approvalLimit < 0) throw new DomainException("The approval limit cannot be negative.");
        if (lowAt < 0 || lowAt >= fixedAmount) throw new DomainException("The low level must be less than the fixed amount.");
        (Name, FixedAmount, ApprovalLimit, LowAt) = (name.Trim(), Money.Round(fixedAmount), approvalLimit is null ? null : Money.Round(approvalLimit.Value), lowAt is null ? null : Money.Round(lowAt.Value));
    }

    /// <summary>Notes that money may leave the box.</summary>
    public void Use()
    {
        if (IsClosed) throw new DomainException($"{Name} is closed.");
        Uses++;
    }

    /// <summary>Gives out the next voucher number.</summary>
    public int TakeVoucher()
    {
        Use();
        return NextVoucher++;
    }

    /// <summary>Closes an empty box.</summary>
    public void Close(decimal balance)
    {
        if (balance != 0) throw new DomainException("Return the cash to the bank or move it to another box first.");
        Use();
        IsClosed = true;
        CancelHandover();
    }

    /// <summary>Opens the box again.</summary>
    public void Reopen() => IsClosed = false;

    /// <summary>Starts handing the box to another member.</summary>
    public void StartHandover(string to)
    {
        if (Same(to, Holder)) throw new DomainException($"{Holder} already holds this box.");
        Use();
        CancelHandover();
        HandoverTo = to;
    }

    /// <summary>Notes the count the new holder has to confirm.</summary>
    public void CountedForHandover(CashCount count)
    {
        if (HandoverTo is not null) HandoverCount = count;
    }

    /// <summary>Stops a handover.</summary>
    public void CancelHandover() => (HandoverTo, HandoverCountId, HandoverCount) = (null, null, null);

    /// <summary>The new holder agrees with the count and takes over; the cash must not have changed since.</summary>
    public void ConfirmHandover(string by, CashCount? count, decimal balance)
    {
        if (HandoverTo is null || !Same(by, HandoverTo)) throw new DomainException("This box is not being handed over to you.");
        if (count is null) throw new DomainException($"{Holder} has to count the cash first.");
        if (count.Counted != balance) throw new DomainException("Money moved since the cash was counted. Count it again first.");
        Use();
        Holder = HandoverTo;
        CancelHandover();
    }

    /// <summary>True when the member looks after the box.</summary>
    public bool IsHeldBy(string? member) => member is not null && Same(member, Holder);

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
