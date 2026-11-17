using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Categorisation;

/// <summary>A spending category, built in or added by the household; bills and items link to it by Id.</summary>
public sealed class SpendingCategory
{
    private SpendingCategory() { Name = string.Empty; }

    /// <summary>Creates a category with a tidy name.</summary>
    public SpendingCategory(string? name, bool builtIn = false)
    {
        var tidy = name?.Trim();
        if (!BillCategory.IsValid(tidy)) throw new DomainException($"Enter a category name of up to {BillCategory.MaxLength} characters.");
        Name = tidy!;
        BuiltIn = builtIn;
    }

    public int Id { get; private set; }
    public string Name { get; private set; }

    /// <summary>Built-in categories can't be removed.</summary>
    public bool BuiltIn { get; private set; }

    /// <summary>True when items bought in this category are added to the pantry.</summary>
    public bool InPantry { get; private set; }

    /// <summary>Chooses whether bought items in this category fill the pantry.</summary>
    public void FillPantry(bool fill) => InPantry = fill;
}
