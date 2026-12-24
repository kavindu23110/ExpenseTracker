using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Organizations;

namespace ExpenseTracker.Domain.Plans;

/// <summary>What an organization can pay for. Higher Ids are higher plans; the app's owner sets the rest.</summary>
public sealed class Plan
{
    public const int FreeId = 1;
    public const int BusinessId = 2;
    public const int ProfessionalId = 3;
    public const int MaxNameLength = 40;

    private Plan() { Name = string.Empty; }

    /// <summary>Creates a plan without prices, which can't be bought yet.</summary>
    public Plan(int id, string name, int? maxMembers, int dailyScans, OrganizationPart parts)
    {
        (Id, Name) = (id, string.Empty);
        Change(name, null, null, maxMembers, dailyScans, parts);
    }

    public int Id { get; private set; }
    public string Name { get; private set; }

    /// <summary>The price in rupees; null when it can't be bought for that time.</summary>
    public decimal? MonthlyPrice { get; private set; }
    public decimal? YearlyPrice { get; private set; }

    /// <summary>How many members can join; null for no limit.</summary>
    public int? MaxMembers { get; private set; }
    public int DailyScans { get; private set; }

    /// <summary>The parts it includes.</summary>
    public OrganizationPart Parts { get; private set; }

    /// <summary>Changes everything about it. What was already paid for stays paid.</summary>
    public void Change(string? name, decimal? monthlyPrice, decimal? yearlyPrice, int? maxMembers, int dailyScans, OrganizationPart parts)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength) throw new DomainException($"Enter a name of up to {MaxNameLength} characters.");
        if (Id == FreeId && (monthlyPrice ?? yearlyPrice) is not null) throw new DomainException("The free plan has no price.");
        if (monthlyPrice <= 0 || yearlyPrice <= 0) throw new DomainException("A price must be above zero.");
        if (maxMembers < 1) throw new DomainException("A plan needs at least one member.");
        if (dailyScans < 0) throw new DomainException("The scans can't be below zero.");
        (Name, MonthlyPrice, YearlyPrice, MaxMembers, DailyScans, Parts) = (name.Trim(), Round(monthlyPrice), Round(yearlyPrice), maxMembers, dailyScans, parts);
    }

    /// <summary>The price for a month or a year; refuses when the owner has not set one.</summary>
    public decimal PriceFor(bool yearly) => (yearly ? YearlyPrice : MonthlyPrice) ?? throw new DomainException($"{Name} can't be bought {(yearly ? "by the year" : "by the month")} yet.");

    private static decimal? Round(decimal? price) => price is { } p ? Money.Round(p) : null;
}
