using System.Net.Mail;

namespace ExpenseTracker.Domain.Household;

/// <summary>An emailed invitation to join; whoever opens its link can create one account.</summary>
public sealed class Invite
{
    public const int DaysOpen = 7;
    public const int MaxEmailLength = 254;

    private Invite() { Email = TokenHash = string.Empty; }

    /// <summary>Creates an invitation; only a hash of the link's token is kept.</summary>
    public Invite(string? email, string token, DateTimeOffset now)
    {
        Email = CleanEmail(email);
        TokenHash = LinkToken.HashOf(token);
        ExpiresOn = now.AddDays(DaysOpen);
    }

    public int Id { get; private set; }
    public string Email { get; private set; }
    public string TokenHash { get; private set; }
    public DateTimeOffset ExpiresOn { get; private set; }

    /// <summary>True when the token is this invitation's and it has not run out.</summary>
    public bool Accepts(string? token, DateTimeOffset now) => LinkToken.Matches(token, TokenHash, ExpiresOn, now);

    /// <summary>Checks an email address and trims it.</summary>
    public static string CleanEmail(string? email)
    {
        var text = email?.Trim() ?? "";
        if (text.Length > MaxEmailLength || !MailAddress.TryCreate(text, out var address) || address.Address != text) throw new DomainException("Enter a valid email address.");
        return text;
    }
}

/// <summary>The account emails are sent from; the single row holds a protected password.</summary>
public sealed class EmailConfig
{
    public const int SingleId = 1;

    public int Id { get; private set; } = SingleId;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; }
    public string Address { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    /// <summary>Where links in emails open the app. Never taken from a visitor, who could point a link at a fake site.</summary>
    public string SiteAddress { get; private set; } = string.Empty;

    /// <summary>Sets where links open, keeping only the site itself.</summary>
    public void ChangeSite(string? address)
    {
        if (!Uri.TryCreate(address?.Trim(), UriKind.Absolute, out var site) || (site.Scheme != Uri.UriSchemeHttp && site.Scheme != Uri.UriSchemeHttps)) throw new DomainException("Enter the site's address, such as http://172.30.0.50:3000.");
        SiteAddress = site.GetLeftPart(UriPartial.Authority);
    }
}
