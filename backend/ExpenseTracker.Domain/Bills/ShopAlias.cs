namespace ExpenseTracker.Domain.Bills;

/// <summary>A shop name the user merged into another; new bills under it are filed at the shop it was merged into.</summary>
public sealed class ShopAlias
{
    private ShopAlias() { Name = Into = string.Empty; }

    /// <summary>Remembers a merged name.</summary>
    public ShopAlias(string name, string into)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(into) || name == into) throw new DomainException("Choose two different shops.");
        Name = name;
        Into = into;
    }

    public int Id { get; private set; }
    public string Name { get; private set; }

    /// <summary>The shop the name was merged into; never itself a merged name.</summary>
    public string Into { get; private set; }

    /// <summary>Points the name at another shop.</summary>
    public void ChangeTo(string into) => Into = into;

    /// <summary>True when two names are the same shop, ignoring capitals and outer spaces.</summary>
    public static bool Same(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>The name to file a shop under.</summary>
    public static string Resolve(IEnumerable<ShopAlias> aliases, string name) => aliases.FirstOrDefault(a => Same(a.Name, name))?.Into ?? name;

    /// <summary>The saved spelling of a shop, so different capitals do not make a second shop; the name itself when it is new.</summary>
    public static string SavedSpelling(IEnumerable<string> shops, string name)
    {
        var alike = shops.Where(s => Same(s, name)).ToList();
        return alike.Contains(name.Trim()) ? name : alike.FirstOrDefault() ?? name;
    }
}
