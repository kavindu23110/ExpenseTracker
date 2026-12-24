namespace ExpenseTracker.Domain.Bills;

/// <summary>Two shop names the user said are different shops, so merging them is not suggested again.</summary>
public sealed class ShopDifference
{
    private ShopDifference() { ShopA = ShopB = string.Empty; }

    /// <summary>Records the answer; the pair is stored in a fixed order.</summary>
    public ShopDifference(string first, string second)
    {
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second) || ShopAlias.Same(first, second)) throw new DomainException("Choose two different shops.");
        (ShopA, ShopB) = ItemMapping.Order(first.Trim(), second.Trim());
    }

    public int Id { get; private set; }
    public string ShopA { get; private set; }
    public string ShopB { get; private set; }

    /// <summary>True when this answer is about the two names.</summary>
    public bool IsAbout(string first, string second) =>
        ShopAlias.Same(ShopA, first) && ShopAlias.Same(ShopB, second) || ShopAlias.Same(ShopA, second) && ShopAlias.Same(ShopB, first);
}
