using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Household;

/// <summary>What a recurring bill usually costs, the day it falls due and its category.</summary>
public sealed record RecurringTerms
{
    /// <summary>Creates validated terms.</summary>
    public RecurringTerms(decimal amount, int dayOfMonth, string category)
    {
        if (amount <= 0) throw new DomainException("The amount must be above zero.");
        if (dayOfMonth is < 1 or > 31) throw new DomainException("The due day must be from 1 to 31.");
        if (!BillCategory.IsValid(category)) throw new DomainException("Choose a valid category.");
        (Amount, DayOfMonth, Category) = (amount, dayOfMonth, category);
    }

    public decimal Amount { get; }
    public int DayOfMonth { get; }
    public string Category { get; }
}

/// <summary>Different terms for some months of a recurring bill.</summary>
public sealed class RecurringBillChange
{
    private RecurringBillChange() { Category = string.Empty; }

    internal RecurringBillChange(RecurringTerms terms, DateOnly from, DateOnly? until)
    {
        (Amount, DayOfMonth, Category) = (terms.Amount, terms.DayOfMonth, terms.Category);
        (From, Until) = (from, until);
    }

    public int Id { get; private set; }

    /// <summary>First day of the first month.</summary>
    public DateOnly From { get; private set; }

    /// <summary>First day of the last month; null when it has no end.</summary>
    public DateOnly? Until { get; private set; }

    public decimal Amount { get; private set; }
    public int DayOfMonth { get; private set; }
    public string Category { get; private set; }

    /// <summary>The terms for these months.</summary>
    public RecurringTerms Terms => new(Amount, DayOfMonth, Category);

    /// <summary>True when the month is one of these.</summary>
    public bool Covers(DateOnly month) => month >= From && (Until is null || month <= Until);
}
