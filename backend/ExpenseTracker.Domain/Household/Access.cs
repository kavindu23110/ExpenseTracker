namespace ExpenseTracker.Domain.Household;

/// <summary>A part of the app a member can be let into.</summary>
public enum AppArea
{
    /// <summary>Bills, statistics, prices and who owes whom.</summary>
    Expenses,

    /// <summary>Budgets, recurring bills, savings goals and categories.</summary>
    Budgets,

    /// <summary>The shopping list and pantry.</summary>
    Shopping,
}

/// <summary>What a member may do in an area; each level includes the ones before it.</summary>
public enum AccessLevel
{
    None = 0,
    View = 1,
    Edit = 2,
}
