namespace ExpenseTracker.Domain.Bills;

/// <summary>Two shop names the user said are different shops, so merging them is not suggested again.</summary>
public sealed class ShopDifference
{
    private ShopDifference() { KeyA = KeyB = string.Empty; }

    /// <summary>Records the answer; the pair is stored in a fixed order.</summary>
    public ShopDifference(string first, string second)
    {
        var (a, b) = (KeyOf(first), KeyOf(second));
        if (a.Length == 0 || b.Length == 0 || a == b) throw new DomainException("Choose two different shops.");
        (KeyA, KeyB) = ItemMapping.Order(a, b);
    }

    public int Id { get; private set; }
    public string KeyA { get; private set; }
    public string KeyB { get; private set; }

    /// <summary>True when this answer is about the two names.</summary>
    public bool IsAbout(string first, string second) => (KeyA, KeyB) == ItemMapping.Order(KeyOf(first), KeyOf(second));

    private static string KeyOf(string name) => name.Trim().ToLowerInvariant();
}
