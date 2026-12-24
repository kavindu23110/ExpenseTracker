namespace ExpenseTracker.Domain.Household;

/// <summary>Things the owner can turn off for a member, on top of the access to each area. Stored as numbers, so keep them.</summary>
[Flags]
public enum Feature
{
    None = 0,
    ScanBills = 1,
    DeleteBills = 2,
    ExportBills = 4,
    WhatsAppBills = 8,
    Statistics = 16,
    Prices = 32,
    WhoOwesWhom = 64,
    ToBuyList = 128,
    Pantry = 256,
    Reminders = 512,
}

/// <summary>Turns features into the names the API uses, and back.</summary>
public static class FeatureNames
{
    private static readonly Dictionary<string, Feature> ByName =
        Enum.GetValues<Feature>().Where(f => f != Feature.None).ToDictionary(f => char.ToLowerInvariant(f.ToString()[0]) + f.ToString()[1..]);

    /// <summary>The name of each feature in the set.</summary>
    public static IReadOnlyList<string> Of(Feature features) => ByName.Where(p => features.HasFlag(p.Value)).Select(p => p.Key).ToList();

    /// <summary>The set of the named features.</summary>
    public static Feature Parse(IEnumerable<string>? names) => (names ?? []).Aggregate(Feature.None, (all, name) =>
        all | (ByName.TryGetValue(name, out var feature) ? feature : throw new DomainException("That feature does not exist.")));
}
