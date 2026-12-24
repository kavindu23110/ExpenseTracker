namespace ExpenseTracker.Domain.Household;

/// <summary>A household or business using the app. Each has a database of its own.</summary>
public sealed class Organization
{
    /// <summary>The organization that was here first; its database also holds the list of them all.</summary>
    public const int FirstId = 1;

    /// <summary>What the first one is called until its owner chooses a name.</summary>
    public const string FirstName = "Home";

    private Organization() { Name = DatabaseName = string.Empty; }

    /// <summary>Creates an organization whose database is still to be made.</summary>
    public Organization(string? name, string databaseName, DateTimeOffset now)
    {
        Name = CleanName(name);
        DatabaseName = databaseName;
        CreatedOn = now;
    }

    public int Id { get; private set; }

    /// <summary>What members type to sign in, and what the app calls itself for them.</summary>
    public string Name { get; private set; }

    /// <summary>Its database; empty for the first one, which uses the server's own.</summary>
    public string DatabaseName { get; private set; }

    public DateTimeOffset CreatedOn { get; private set; }

    /// <summary>False while its database is being made; nobody can use it until then.</summary>
    public bool IsReady { get; private set; }

    /// <summary>The day the scans were counted.</summary>
    public DateOnly? ScansOn { get; private set; }

    /// <summary>Bills scanned on that day.</summary>
    public int Scans { get; private set; }

    /// <summary>Changes the name.</summary>
    public void Rename(string? name) => Name = CleanName(name);

    /// <summary>Opens it for use.</summary>
    public void Open() => IsReady = true;

    /// <summary>Trims and checks a name.</summary>
    public static string CleanName(string? name)
    {
        var text = name?.Trim() ?? "";
        if (text.Length is 0 or > Branding.MaxNameLength || text.Any(char.IsControl)) throw new DomainException($"Enter your organization's name, up to {Branding.MaxNameLength} characters.");
        return text;
    }
}
