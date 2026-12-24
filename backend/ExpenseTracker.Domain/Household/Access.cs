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

/// <summary>What a member of an organization does besides entering bills. Stored as numbers, so keep them.</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(Bills.CamelCaseEnum<MemberRole>))]
public enum MemberRole
{
    Member = 0,

    /// <summary>Approves and rejects bills above the limit, except their own.</summary>
    Approver = 1,

    /// <summary>Sees and exports every record, and changes none.</summary>
    Accountant = 2,
}
