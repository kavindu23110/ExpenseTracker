using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Household;

/// <summary>A bill that comes every month, such as electricity, water or rent.</summary>
public sealed class RecurringBill
{
    public const string Paid = "paid";
    public const string Overdue = "overdue";
    public const string DueSoon = "dueSoon";
    public const string Upcoming = "upcoming";

    private readonly List<RecurringBillChange> _changes = [];

    private RecurringBill() { Name = Category = string.Empty; }

    /// <summary>Creates a validated bill; a late day falls on the last day of shorter months.</summary>
    public RecurringBill(string name, decimal amount, int dayOfMonth, string category)
    {
        Name = CheckName(name);
        var terms = new RecurringTerms(amount, dayOfMonth, category);
        (Amount, DayOfMonth, Category) = (terms.Amount, terms.DayOfMonth, terms.Category);
    }

    public int Id { get; private set; }
    public string Name { get; private set; }

    /// <summary>The usual amount in months without a change; read <see cref="TermsOn"/> for a given month.</summary>
    public decimal Amount { get; private set; }
    public int DayOfMonth { get; private set; }
    public string Category { get; private set; }
    public DateOnly? LastPaid { get; private set; }

    /// <summary>Months with different terms; they never overlap.</summary>
    public IReadOnlyList<RecurringBillChange> Changes => _changes;

    /// <summary>True when each month adds a bill that still has to be paid.</summary>
    public bool AddsUnpaid { get; private set; }

    /// <summary>Chooses between adding a paid bill and one to pay later.</summary>
    public void AddUnpaid(bool unpaid) => AddsUnpaid = unpaid;

    /// <summary>Renames the bill.</summary>
    public void Rename(string name) => Name = CheckName(name);

    /// <summary>The terms in the given date's month.</summary>
    public RecurringTerms TermsOn(DateOnly date) =>
        _changes.FirstOrDefault(c => c.Covers(MonthOf(date)))?.Terms ?? new RecurringTerms(Amount, DayOfMonth, Category);

    /// <summary>Uses other terms from one month until another, both included, or for good; other months keep theirs.</summary>
    public void Change(RecurringTerms terms, DateOnly from, DateOnly? until)
    {
        var first = MonthOf(from);
        DateOnly? last = until is { } u ? MonthOf(u) : null;
        if (last < first) throw new DomainException("The last month can't be before the first.");
        foreach (var old in _changes.Where(c => (last is null || c.From <= last) && (c.Until is null || c.Until >= first)).ToList())
        {
            _changes.Remove(old);
            if (old.From < first) _changes.Add(new RecurringBillChange(old.Terms, old.From, first.AddMonths(-1)));
            if (last is { } end && (old.Until is null || old.Until > end)) _changes.Add(new RecurringBillChange(old.Terms, end.AddMonths(1), old.Until));
        }
        _changes.Add(new RecurringBillChange(terms, first, last));
    }

    /// <summary>Months after the given one in which the terms become different, soonest first.</summary>
    public IReadOnlyList<(DateOnly Month, RecurringTerms Terms)> UpcomingChanges(DateOnly today) =>
        _changes.SelectMany(c => new[] { c.From, c.Until?.AddMonths(1) }).OfType<DateOnly>()
            .Where(m => m > MonthOf(today)).Distinct().Order()
            .Where(m => TermsOn(m) != TermsOn(m.AddMonths(-1)))
            .Select(m => (m, TermsOn(m))).ToList();

    private static string CheckName(string name) => string.IsNullOrWhiteSpace(name) ? throw new DomainException("Enter a name for the bill.") : name.Trim();

    private static DateOnly MonthOf(DateOnly date) => new(date.Year, date.Month, 1);

    /// <summary>The due date in the given date's month.</summary>
    public DateOnly DueDate(DateOnly today) =>
        new(today.Year, today.Month, Math.Min(TermsOn(today).DayOfMonth, DateTime.DaysInMonth(today.Year, today.Month)));

    /// <summary>True when this month's bill has been paid.</summary>
    public bool IsPaid(DateOnly today) => LastPaid is { } p && p.Year == today.Year && p.Month == today.Month;

    /// <summary>Paid, overdue, due within the reminder window, or upcoming.</summary>
    public string Status(DateOnly today, int reminderDays)
    {
        if (IsPaid(today)) return Paid;
        var due = DueDate(today);
        if (due < today) return Overdue;
        return due.DayNumber - today.DayNumber <= reminderDays ? DueSoon : Upcoming;
    }

    /// <summary>Marks this month's bill as paid.</summary>
    public void MarkPaid(DateOnly today)
    {
        if (IsPaid(today)) throw new DomainException($"{Name} is already paid this month.");
        LastPaid = today;
    }
}
