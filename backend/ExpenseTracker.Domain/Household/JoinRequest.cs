namespace ExpenseTracker.Domain.Household;

/// <summary>Someone who registered and waits for the owner; kept apart from members until approved.</summary>
public sealed class JoinRequest
{
    /// <summary>How many can wait at once, so strangers cannot fill the list.</summary>
    public const int MaxWaiting = 20;

    private JoinRequest() { Name = PasswordHash = string.Empty; }

    /// <summary>Creates a request with an already hashed password.</summary>
    public JoinRequest(string name, string passwordHash, DateTimeOffset requestedOn)
    {
        Name = AppUser.CleanName(name);
        PasswordHash = passwordHash;
        RequestedOn = requestedOn;
    }

    public int Id { get; private set; }
    public string Name { get; private set; }
    public string PasswordHash { get; private set; }
    public DateTimeOffset RequestedOn { get; private set; }
}
