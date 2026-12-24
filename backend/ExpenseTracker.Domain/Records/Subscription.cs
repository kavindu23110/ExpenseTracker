using System.Text.Json.Serialization;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Organizations;

namespace ExpenseTracker.Domain.Records;

/// <summary>How often a subscription renews. The number is the months in between, so keep them.</summary>
[JsonConverter(typeof(CamelCaseEnum<RenewalCycle>))]
public enum RenewalCycle
{
    Monthly = 1,
    Quarterly = 3,
    Yearly = 12,
}

/// <summary>What a subscription costs and when, as typed in. The cost is in its own currency when it has one.</summary>
public sealed record SubscriptionTerms(string? Name, string Supplier, string Category, decimal Cost, string? Currency, decimal? Rate, RenewalCycle Cycle, DateOnly RenewsOn, int? NoticeDays, string? Responsible, int? Users, string? Note, bool ChargedAutomatically);

/// <summary>A service an organization pays for, such as software or internet.</summary>
public sealed class Subscription
{
    public const int MaxNameLength = 100;
    public const int MaxNoteLength = 500;

    private Subscription() { Name = Supplier = Category = string.Empty; }

    /// <summary>Creates a validated subscription.</summary>
    public Subscription(SubscriptionTerms terms)
    {
        Name = Supplier = Category = string.Empty;
        Change(terms);
    }

    public int Id { get; private set; }
    public string Name { get; private set; }
    public string Supplier { get; private set; }
    public string Category { get; private set; }

    /// <summary>What one renewal costs, in <see cref="Currency"/> or in rupees.</summary>
    public decimal Cost { get; private set; }
    public string? Currency { get; private set; }
    public decimal? Rate { get; private set; }
    public RenewalCycle Cycle { get; private set; }
    public DateOnly RenewsOn { get; private set; }

    /// <summary>The day it renews on; shorter months use their last day.</summary>
    public int RenewalDay { get; private set; }

    /// <summary>How many days before a renewal it has to be cancelled.</summary>
    public int? NoticeDays { get; private set; }
    public string? Responsible { get; private set; }
    public int? Users { get; private set; }
    public string? Note { get; private set; }

    /// <summary>True when the money is taken by itself, so a renewal adds a paid bill.</summary>
    public bool ChargedAutomatically { get; private set; }
    public DateOnly? CancelledOn { get; private set; }

    /// <summary>Stops two copies of the app from renewing it at the same time.</summary>
    public byte[] Version { get; private set; } = [];

    /// <summary>One renewal in rupees.</summary>
    public decimal CostInRupees => Money.Round(Cost * (Rate ?? 1));

    /// <summary>The cost spread over the months it covers.</summary>
    public decimal MonthlyCost => Money.Round(CostInRupees / (int)Cycle);

    /// <summary>The last day to cancel before the next renewal; null when not recorded.</summary>
    public DateOnly? CancelBy => NoticeDays is { } days ? RenewsOn.AddDays(-days) : null;

    /// <summary>Changes everything about it; past bills stay as they are.</summary>
    public void Change(SubscriptionTerms t)
    {
        if (string.IsNullOrWhiteSpace(t.Name) || t.Name.Trim().Length > MaxNameLength) throw new DomainException($"Enter a name of up to {MaxNameLength} characters.");
        if (string.IsNullOrWhiteSpace(t.Supplier)) throw new DomainException("Enter who provides it.");
        if (t.Cost <= 0) throw new DomainException("The cost must be above zero.");
        if (!Enum.IsDefined(t.Cycle)) throw new DomainException("Choose how often it renews.");
        if (t.NoticeDays is < 0 or > 365) throw new DomainException("The days to cancel must be between 0 and 365.");
        if (t.Users is <= 0) throw new DomainException("The number of users must be above zero.");
        var currency = string.IsNullOrWhiteSpace(t.Currency) ? null : t.Currency.Trim().ToUpperInvariant();
        if (currency is not null) BillExtras.CheckCurrency(currency, t.Rate);
        (Name, Supplier, Category, Cost, Currency, Rate) = (t.Name.Trim(), t.Supplier.Trim(), t.Category, Money.Round(t.Cost), currency, currency is null ? null : Math.Round(t.Rate!.Value, 6));
        if (RenewsOn != t.RenewsOn) RenewalDay = t.RenewsOn.Day;
        (Cycle, RenewsOn, NoticeDays, Responsible, Users, Note, ChargedAutomatically) = (t.Cycle, t.RenewsOn, t.NoticeDays, t.Responsible, t.Users, OrganizationSettings.Clean(t.Note, MaxNoteLength, "note"), t.ChargedAutomatically);
    }

    /// <summary>Moves on to the next renewal and returns the date of this one.</summary>
    public DateOnly Renew()
    {
        var date = RenewsOn;
        var next = new DateOnly(date.Year, date.Month, 1).AddMonths((int)Cycle);
        RenewsOn = next.AddDays(Math.Min(RenewalDay, DateTime.DaysInMonth(next.Year, next.Month)) - 1);
        return date;
    }

    /// <summary>Stops the renewals and keeps the history.</summary>
    public void Cancel(DateOnly on)
    {
        if (CancelledOn is not null) throw new DomainException("This subscription is already cancelled.");
        CancelledOn = on;
    }

    /// <summary>Starts it again; a renewal date that has passed moves on without adding bills.</summary>
    public void Resume(DateOnly today)
    {
        CancelledOn = null;
        while (RenewsOn < today) Renew();
    }

    /// <summary>Follows a supplier that was merged into another shop.</summary>
    public void FollowSupplier(string shop) => Supplier = shop;
}
