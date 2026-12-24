using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;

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
        TokenHash = HashOf(token);
        ExpiresOn = now.AddDays(DaysOpen);
    }

    public int Id { get; private set; }
    public string Email { get; private set; }
    public string TokenHash { get; private set; }
    public DateTimeOffset ExpiresOn { get; private set; }

    /// <summary>Makes an unguessable token for a link.</summary>
    public static string NewToken() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    /// <summary>True when the token is this invitation's and it has not run out.</summary>
    public bool Accepts(string? token, DateTimeOffset now) => !string.IsNullOrEmpty(token) && now < ExpiresOn && HashOf(token) == TokenHash;

    /// <summary>Checks an email address and trims it.</summary>
    public static string CleanEmail(string? email)
    {
        var text = email?.Trim() ?? "";
        if (text.Length > MaxEmailLength || !MailAddress.TryCreate(text, out var address) || address.Address != text) throw new DomainException("Enter a valid email address.");
        return text;
    }

    private static string HashOf(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

/// <summary>The email account invitations are sent from; the single row holds a protected password.</summary>
public sealed class EmailConfig
{
    public const int SingleId = 1;

    public int Id { get; private set; } = SingleId;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; }
    public string Address { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
