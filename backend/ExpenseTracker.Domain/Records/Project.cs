using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Records;

/// <summary>A project or department that bills belong to.</summary>
public sealed class Project
{
    public const int MaxNameLength = 80;

    private Project() { Name = string.Empty; }

    /// <summary>Creates a validated project.</summary>
    public Project(string? name, decimal? budget, bool isMonthly)
    {
        Name = string.Empty;
        Change(name, budget, isMonthly, hidden: false);
    }

    public int Id { get; private set; }
    public string Name { get; private set; }

    /// <summary>What may be spent on it; null for no budget.</summary>
    public decimal? Budget { get; private set; }

    /// <summary>True when the budget is for each month, false for the whole project.</summary>
    public bool IsMonthly { get; private set; }

    /// <summary>True when it can't be picked for new bills.</summary>
    public bool IsHidden { get; private set; }

    /// <summary>Changes everything about the project.</summary>
    public void Change(string? name, decimal? budget, bool isMonthly, bool hidden)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength) throw new DomainException($"Enter a name of up to {MaxNameLength} characters.");
        if (budget is <= 0) throw new DomainException("The budget must be above zero.");
        (Name, Budget, IsMonthly, IsHidden) = (name.Trim(), budget is { } b ? Money.Round(b) : null, isMonthly, hidden);
    }

    /// <summary>What was spent on it that its budget is about.</summary>
    public decimal Spent(IEnumerable<Bill> bills, DateOnly today) =>
        bills.Where(b => b.ProjectId == Id && b.Counts && (!IsMonthly || (b.Date.Year == today.Year && b.Date.Month == today.Month))).Sum(b => b.Amount);
}
