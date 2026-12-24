namespace ExpenseTracker.Domain.Household;

/// <summary>A household member who can sign in; all members share the same data.</summary>
public sealed class AppUser
{
    public const int MinPasswordLength = 8;

    private AppUser() { Name = PasswordHash = string.Empty; }

    /// <summary>Creates a member with an already hashed password.</summary>
    public AppUser(string name, string passwordHash, bool isOwner)
    {
        Name = CleanName(name);
        PasswordHash = passwordHash;
        IsOwner = isOwner;
    }

    public int Id { get; private set; }
    public string Name { get; private set; }
    public string PasswordHash { get; private set; }
    public bool IsOwner { get; private set; }
    public string? WhatsAppNumber { get; private set; }

    /// <summary>Where a link to choose a new password can be sent.</summary>
    public string? Email { get; private set; }

    /// <summary>When the member's photo last changed; null without one.</summary>
    public DateTimeOffset? PhotoChangedOn { get; private set; }

    public AccessLevel ExpensesAccess { get; private set; } = AccessLevel.Edit;
    public AccessLevel BudgetsAccess { get; private set; } = AccessLevel.Edit;
    public AccessLevel ShoppingAccess { get; private set; } = AccessLevel.Edit;

    /// <summary>The member's part in an organization's approvals; always Member in the household.</summary>
    public MemberRole Role { get; private set; }

    /// <summary>What the owner turned off for this member.</summary>
    public Feature FeaturesOff { get; private set; }

    /// <summary>The member's own colours; null follows the household's.</summary>
    public string? MainColour { get; private set; }
    public string? HighlightColour { get; private set; }

    /// <summary>True for someone who left; kept so the bills and payments they made still name them.</summary>
    public bool IsRemoved { get; private set; }

    /// <summary>Checks a member's name and trims it.</summary>
    public static string CleanName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 50) throw new DomainException("Enter a name of up to 50 characters.");
        return name.Trim();
    }

    /// <summary>Checks a password meets the minimum before it is hashed.</summary>
    public static void CheckPassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength) throw new DomainException($"Use a password of at least {MinPasswordLength} characters.");
    }

    /// <summary>Links the number this member sends bills from; blank unlinks it.</summary>
    public void LinkWhatsApp(string? number)
    {
        var digits = WhatsAppWebhook.NormaliseNumber(number);
        if (digits.Length is > 0 and (< 8 or > 15)) throw new DomainException("Enter the WhatsApp number with its country code.");
        WhatsAppNumber = digits.Length == 0 ? null : digits;
    }

    /// <summary>What the member may do in an area; the owner may do everything.</summary>
    public AccessLevel AccessTo(AppArea area) => IsOwner ? AccessLevel.Edit : area switch
    {
        // An accountant sees the records without changing them, and an approver has to see what they decide on.
        AppArea.Expenses when Role == MemberRole.Accountant => AccessLevel.View,
        AppArea.Expenses when Role == MemberRole.Approver && ExpensesAccess == AccessLevel.None => AccessLevel.View,
        AppArea.Budgets when Role == MemberRole.Accountant && BudgetsAccess == AccessLevel.Edit => AccessLevel.View,
        AppArea.Expenses => ExpensesAccess,
        AppArea.Budgets => BudgetsAccess,
        AppArea.Shopping => ShoppingAccess,
        _ => AccessLevel.None,
    };

    /// <summary>Sets what the member may do in each area.</summary>
    public void ChangeAccess(AccessLevel expenses, AccessLevel budgets, AccessLevel shopping)
    {
        if (IsOwner) throw new DomainException("The owner always has full access.");
        if (!Enum.IsDefined(expenses) || !Enum.IsDefined(budgets) || !Enum.IsDefined(shopping)) throw new DomainException("Choose no access, view only or can edit.");
        (ExpensesAccess, BudgetsAccess, ShoppingAccess) = (expenses, budgets, shopping);
    }

    /// <summary>Makes the member an approver, an accountant or neither.</summary>
    public void ChangeRole(MemberRole role)
    {
        if (IsOwner) throw new DomainException("The owner can already do everything.");
        if (!Enum.IsDefined(role)) throw new DomainException("Choose member, approver or accountant.");
        Role = role;
    }

    /// <summary>True for whoever may approve bills.</summary>
    public bool CanApprove => IsOwner || Role == MemberRole.Approver;

    /// <summary>True unless the owner turned the feature off; nothing is off for the owner.</summary>
    public bool Has(Feature feature) => IsOwner || (FeaturesOff & feature) == Feature.None;

    /// <summary>Replaces what is turned off.</summary>
    public void TurnOff(Feature features)
    {
        if (IsOwner) throw new DomainException("The owner always has every feature.");
        FeaturesOff = features;
    }

    /// <summary>Chooses the member's own colours; blank follows the household's.</summary>
    public void ChangeTheme(string? main, string? highlight) => (MainColour, HighlightColour) = (ThemeColour.Clean(main), ThemeColour.Clean(highlight));

    /// <summary>Takes the member out of the household; they can no longer sign in or send bills.</summary>
    public void Remove()
    {
        if (IsOwner) throw new DomainException("The owner cannot be removed.");
        IsRemoved = true;
        PasswordHash = string.Empty;
        WhatsAppNumber = Email = null;
        PhotoChangedOn = null;
    }

    /// <summary>Goes up when the password changes, which ends the sessions started before it.</summary>
    public int SessionVersion { get; private set; }

    /// <summary>Changes the member's name; what they paid is linked to them, so it follows.</summary>
    public void Rename(string? name) => Name = CleanName(name);

    /// <summary>Sets the email address; null removes it.</summary>
    public void ChangeEmail(string? email) => Email = email is null ? null : Invite.CleanEmail(email);

    /// <summary>Notes a new photo, or none.</summary>
    public void PhotoChanged(DateTimeOffset? on) => PhotoChangedOn = on;

    /// <summary>Sets a new password, already hashed, and ends earlier sessions.</summary>
    public void ChangePassword(string passwordHash)
    {
        PasswordHash = passwordHash;
        SessionVersion++;
    }

    /// <summary>Stores a stronger hash of the same password.</summary>
    public void ChangeHash(string passwordHash) => PasswordHash = passwordHash;
}
