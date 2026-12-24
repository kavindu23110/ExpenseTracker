namespace ExpenseTracker.Domain.Household;

/// <summary>An emailed link that lets a member choose a new password, once.</summary>
public sealed class PasswordReset
{
    public static readonly TimeSpan Open = TimeSpan.FromHours(1);

    /// <summary>How long before another link can be asked for, so nobody can flood a member's inbox.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromMinutes(1);

    private PasswordReset() { TokenHash = string.Empty; }

    /// <summary>Creates a link for a member.</summary>
    public PasswordReset(int userId, string token, DateTimeOffset now)
    {
        UserId = userId;
        TokenHash = LinkToken.HashOf(token);
        ExpiresOn = now + Open;
    }

    public int Id { get; private set; }
    public int UserId { get; private set; }
    public string TokenHash { get; private set; }
    public DateTimeOffset ExpiresOn { get; private set; }

    /// <summary>True when the token is this link's and it has not run out.</summary>
    public bool Accepts(string? token, DateTimeOffset now) => LinkToken.Matches(token, TokenHash, ExpiresOn, now);

    /// <summary>True while it is too early to send another.</summary>
    public bool JustSent(DateTimeOffset now) => now < ExpiresOn - Open + Pause;
}
