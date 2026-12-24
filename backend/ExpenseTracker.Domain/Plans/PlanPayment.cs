using System.Text.Json.Serialization;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Organizations;

namespace ExpenseTracker.Domain.Plans;

/// <summary>How a plan is paid. Stored as numbers, so keep them.</summary>
[JsonConverter(typeof(CamelCaseEnum<PlanPaymentMethod>))]
public enum PlanPaymentMethod
{
    BankTransfer = 1,
    Card = 2,
}

/// <summary>Where a payment stands. Stored as numbers, so keep them.</summary>
[JsonConverter(typeof(CamelCaseEnum<PlanPaymentStatus>))]
public enum PlanPaymentStatus
{
    /// <summary>A slip to look at, or a card payment nobody has confirmed.</summary>
    Waiting = 0,
    Paid = 1,
    Refused = 2,
    Cancelled = 3,

    /// <summary>The card payment did not go through.</summary>
    Failed = 4,

    /// <summary>The bank took a card payment back later.</summary>
    ChargedBack = 5,
}

/// <summary>One payment for a plan, with the price it was started at.</summary>
public sealed class PlanPayment
{
    public const int MaxReasonLength = 300;

    private PlanPayment() { PlanName = Reference = By = string.Empty; }

    /// <summary>Starts a payment.</summary>
    public PlanPayment(int organizationId, Plan plan, bool yearly, PlanPaymentMethod method, string reference, string by, DateTimeOffset now) =>
        (OrganizationId, PlanId, PlanName, IsYearly, Amount, Method, Reference, By, CreatedOn) = (organizationId, plan.Id, plan.Name, yearly, plan.PriceFor(yearly), method, reference, by, now);

    public int Id { get; private set; }
    public int OrganizationId { get; private set; }
    public int PlanId { get; private set; }
    public string PlanName { get; private set; }
    public bool IsYearly { get; private set; }
    public decimal Amount { get; private set; }
    public PlanPaymentMethod Method { get; private set; }

    /// <summary>Written on a transfer, or the order number at the card company.</summary>
    public string Reference { get; private set; }

    /// <summary>The member who started it.</summary>
    public string By { get; private set; }
    public DateTimeOffset CreatedOn { get; private set; }
    public PlanPaymentStatus Status { get; private set; }
    public DateTimeOffset? DecidedOn { get; private set; }
    public string? Reason { get; private set; }

    /// <summary>The card company's own number for it.</summary>
    public string? CompanyPaymentId { get; private set; }

    /// <summary>The days it paid for.</summary>
    public DateOnly? From { get; private set; }
    public DateOnly? Until { get; private set; }

    /// <summary>Stops the same payment from being counted twice at once.</summary>
    public byte[] Version { get; private set; } = [];

    /// <summary>Counts the payment and adds its time to the organization's plan. A card payment that failed before can still go through.</summary>
    public void Accept(OrganizationPlan of, Plan plan, DateOnly today, DateTimeOffset now, string? companyPaymentId = null)
    {
        if (Status != PlanPaymentStatus.Waiting && !(Method == PlanPaymentMethod.Card && Status == PlanPaymentStatus.Failed)) throw new DomainException("This payment was already decided on.");
        var (from, until) = of.Pay(plan, Amount, IsYearly, today);
        (Status, DecidedOn, From, Until, CompanyPaymentId) = (PlanPaymentStatus.Paid, now, from, until, companyPaymentId);
    }

    /// <summary>Refuses a slip, with the reason.</summary>
    public void Refuse(string? reason, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > MaxReasonLength) throw new DomainException($"Enter the reason, in up to {MaxReasonLength} characters.");
        End(PlanPaymentStatus.Refused, now);
        Reason = reason.Trim();
    }

    /// <summary>Takes back a slip nobody decided on.</summary>
    public void Cancel(DateTimeOffset now) => End(PlanPaymentStatus.Cancelled, now);

    /// <summary>Notes a card payment that did not go through; one that was paid stays paid.</summary>
    public void Fail(DateTimeOffset now)
    {
        if (Status == PlanPaymentStatus.Waiting) End(PlanPaymentStatus.Failed, now);
    }

    /// <summary>Notes that the bank took the money back, and takes the days it paid for from the plan.</summary>
    public void ChargeBack(OrganizationPlan of, DateTimeOffset now)
    {
        if (Status != PlanPaymentStatus.Paid) return;
        of.TakeBack(From!.Value, Until!.Value);
        (Status, DecidedOn) = (PlanPaymentStatus.ChargedBack, now);
    }

    private void End(PlanPaymentStatus status, DateTimeOffset now)
    {
        if (Status != PlanPaymentStatus.Waiting) throw new DomainException("This payment was already decided on.");
        (Status, DecidedOn) = (status, now);
    }
}

/// <summary>The slip of a bank transfer, kept apart so lists stay small.</summary>
public sealed class PlanSlip
{
    private PlanSlip() { ContentType = string.Empty; Data = []; }

    /// <summary>Keeps a checked file.</summary>
    public PlanSlip(PlanPayment payment, string contentType, byte[] data) => (Payment, ContentType, Data) = (payment, contentType, data);

    public int PaymentId { get; private set; }
    public PlanPayment? Payment { get; private set; }
    public string ContentType { get; private set; }
    public byte[] Data { get; private set; }
}

/// <summary>The bank details organizations pay to; there is a single row.</summary>
public sealed class BillingSettings
{
    public const int SingleId = 1;
    public const int MaxBankDetailsLength = 500;

    public int Id { get; private set; } = SingleId;
    public string? BankDetails { get; private set; }

    /// <summary>Changes the bank details; blank means transfers can't be used.</summary>
    public void Change(string? bankDetails) => BankDetails = OrganizationSettings.Clean(bankDetails, MaxBankDetailsLength, "bank details");
}
