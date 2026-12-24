using System.Text.RegularExpressions;

namespace ExpenseTracker.Domain.Household;

/// <summary>The two colours a theme is built from; the app works out the rest.</summary>
public static partial class ThemeColour
{
    /// <summary>Checks a colour such as #43184c; blank means none chosen.</summary>
    public static string? Clean(string? colour)
    {
        if (string.IsNullOrWhiteSpace(colour)) return null;
        var text = colour.Trim().ToLowerInvariant();
        return Hex().IsMatch(text) ? text : throw new DomainException("Choose a colour written like #43184c.");
    }

    [GeneratedRegex(@"\A#[0-9a-f]{6}\z")]
    private static partial Regex Hex();
}

/// <summary>The household's own name, colours and logo; there is a single row.</summary>
public sealed class Branding
{
    public const int SingleId = 1;
    public const int MaxNameLength = 40;
    public const int MaxLogoBytes = 1024 * 1024;
    public const string DefaultName = "Expense tracker";

    public int Id { get; private set; } = SingleId;
    public string Name { get; private set; } = DefaultName;
    public string? MainColour { get; private set; }
    public string? HighlightColour { get; private set; }
    public byte[]? Logo { get; private set; }
    public string? LogoType { get; private set; }

    /// <summary>Goes up with each new logo, so browsers fetch it again.</summary>
    public int LogoVersion { get; private set; }

    /// <summary>Changes the name and colours; a blank name goes back to the app's own.</summary>
    public void Change(string? name, string? main, string? highlight)
    {
        var text = string.IsNullOrWhiteSpace(name) ? DefaultName : name.Trim();
        if (text.Length > MaxNameLength || text.Any(char.IsControl)) throw new DomainException($"Use a name of up to {MaxNameLength} characters.");
        Name = text;
        MainColour = ThemeColour.Clean(main);
        HighlightColour = ThemeColour.Clean(highlight);
    }

    /// <summary>Sets the logo, or removes it when null.</summary>
    public void ChangeLogo(byte[]? logo)
    {
        var type = logo is null ? null : Bills.BillFileType.Detect(logo);
        if (logo is not null && (type is null || !type.StartsWith("image/", StringComparison.Ordinal))) throw new DomainException("Choose a JPG, PNG or WEBP picture.");
        if (logo?.Length > MaxLogoBytes) throw new DomainException("Choose a picture smaller than 1 MB.");
        Logo = logo;
        LogoType = type;
        LogoVersion++;
    }
}
