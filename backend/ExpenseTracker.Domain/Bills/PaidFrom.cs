using System.Text.Json;
using System.Text.Json.Serialization;

namespace ExpenseTracker.Domain.Bills;

/// <summary>Where the money for a payment came from. Stored as numbers, so keep them.</summary>
[JsonConverter(typeof(CamelCaseEnum<PaidFrom>))]
public enum PaidFrom
{
    /// <summary>A cash box of the organization.</summary>
    PettyCash = 1,

    /// <summary>The member's own money, which the organization owes them.</summary>
    OwnMoney = 2,

    /// <summary>The organization's bank account or card.</summary>
    BankOrCard = 3,
}

/// <summary>Whether a bill counts yet. Stored as numbers, so keep them.</summary>
[JsonConverter(typeof(CamelCaseEnum<BillStatus>))]
public enum BillStatus
{
    /// <summary>Part of every total.</summary>
    Counted = 0,

    /// <summary>Above the approval limit and not decided on yet.</summary>
    Waiting = 1,

    /// <summary>Refused by an approver; kept, never counted.</summary>
    Rejected = 2,
}

/// <summary>Writes an enum by name, such as "pettyCash", and refuses numbers.</summary>
public sealed class CamelCaseEnum<T>() : JsonStringEnumConverter<T>(JsonNamingPolicy.CamelCase, allowIntegerValues: false) where T : struct, Enum;

/// <summary>Where a bill's money comes from; the box, advance and voucher number only go with petty cash.</summary>
public sealed record PaymentSource(PaidFrom From, int? CashBoxId = null, int? AdvanceId = null, int? VoucherNo = null);

/// <summary>Money paid towards a bill; below zero when it came back as a refund.</summary>
public sealed class BillPayment
{
    private BillPayment() { }

    /// <summary>Records a payment.</summary>
    public BillPayment(DateOnly date, decimal amount, PaymentSource source) => Change(date, amount, source);

    public int Id { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal Amount { get; private set; }
    public PaidFrom From { get; private set; }

    /// <summary>The cash box, for petty cash.</summary>
    public int? CashBoxId { get; private set; }

    /// <summary>The advance this was spent from; its cash left the box when it was given.</summary>
    public int? AdvanceId { get; private set; }

    /// <summary>The number of the voucher in its box.</summary>
    public int? VoucherNo { get; private set; }

    /// <summary>True when the money comes from the same place.</summary>
    public bool IsFrom(PaidFrom? from, int? cashBoxId, int? advanceId) => From == from && CashBoxId == cashBoxId && AdvanceId == advanceId;

    /// <summary>Where the money came from.</summary>
    public PaymentSource Source => new(From, CashBoxId, AdvanceId, VoucherNo);

    /// <summary>Corrects the payment.</summary>
    internal void Change(DateOnly date, decimal amount, PaymentSource source)
    {
        if (!Enum.IsDefined(source.From)) throw new DomainException("Choose where the money came from.");
        if (source.From == PaidFrom.PettyCash != source.CashBoxId is not null) throw new DomainException("Choose the cash box.");
        (Date, Amount, From, CashBoxId, AdvanceId, VoucherNo) = (date, Money.Round(amount), source.From, source.CashBoxId, source.AdvanceId, source.VoucherNo);
    }
}
