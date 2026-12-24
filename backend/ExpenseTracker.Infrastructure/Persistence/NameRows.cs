namespace ExpenseTracker.Infrastructure.Persistence;

/// <summary>A shop name that bills, charts, merges and learned categories link to by Id.</summary>
public sealed class ShopRow
{
    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
}

/// <summary>An item key that bill lines, the pantry, the to buy list and item answers link to by Id.</summary>
public sealed class ItemRow
{
    public int Id { get; private set; }
    public string Key { get; private set; } = string.Empty;
}
