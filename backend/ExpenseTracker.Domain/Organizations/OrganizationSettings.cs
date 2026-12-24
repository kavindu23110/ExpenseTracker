using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Organizations;

/// <summary>Parts of the app only registered organizations can use, each turned on by the owner. Stored as numbers, so keep them.</summary>
[Flags]
public enum OrganizationPart
{
    None = 0,
    PettyCash = 1,
    SupplierBills = 2,
    TaxAndSuppliers = 4,
    Projects = 8,
    NotesAndFiles = 16,
    Subscriptions = 32,
    AccountCodes = 64,
    ForeignCurrency = 128,
    BankMatching = 256,
    MonthClosing = 512,
}

/// <summary>Turns parts into the names the API uses, and back.</summary>
public static class OrganizationParts
{
    private static readonly Dictionary<string, OrganizationPart> ByName =
        Enum.GetValues<OrganizationPart>().Where(p => p != OrganizationPart.None).ToDictionary(p => char.ToLowerInvariant(p.ToString()[0]) + p.ToString()[1..]);

    /// <summary>The name of each part in the set.</summary>
    public static IReadOnlyList<string> Of(OrganizationPart parts) => ByName.Where(p => parts.HasFlag(p.Value)).Select(p => p.Key).ToList();

    /// <summary>The set of the named parts.</summary>
    public static OrganizationPart Parse(IEnumerable<string>? names) => (names ?? []).Aggregate(OrganizationPart.None, (all, name) =>
        all | (ByName.TryGetValue(name, out var part) ? part : throw new DomainException("That feature does not exist.")));
}

/// <summary>What the owner of an organization chose for its records; there is a single row.</summary>
public sealed class OrganizationSettings
{
    public const int SingleId = 1;
    public const int MaxAddressLength = 300;
    public const int MaxShortLength = 50;

    public int Id { get; private set; } = SingleId;

    /// <summary>The parts turned on.</summary>
    public OrganizationPart PartsOn { get; private set; }

    /// <summary>Bills above this wait for approval; null for no limit.</summary>
    public decimal? ApprovalLimit { get; private set; }

    /// <summary>Printed on vouchers and reports.</summary>
    public string? Address { get; private set; }
    public string? Phone { get; private set; }
    public string? RegistrationNumber { get; private set; }
    public string? TaxNumber { get; private set; }

    /// <summary>Replaces what is turned on. Data of a part that is off is kept.</summary>
    public void TurnOn(OrganizationPart parts) => PartsOn = parts;

    /// <summary>Changes the approval limit; null for none.</summary>
    public void ChangeApprovalLimit(decimal? limit)
    {
        if (limit < 0) throw new DomainException("The approval limit cannot be negative.");
        ApprovalLimit = limit is null ? null : Money.Round(limit.Value);
    }

    /// <summary>Changes the details printed on vouchers and reports.</summary>
    public void ChangeDetails(string? address, string? phone, string? registrationNumber, string? taxNumber) =>
        (Address, Phone, RegistrationNumber, TaxNumber) =
        (Clean(address, MaxAddressLength, "address"), Clean(phone, MaxShortLength, "phone number"), Clean(registrationNumber, MaxShortLength, "registration number"), Clean(taxNumber, MaxShortLength, "tax number"));

    /// <summary>Trims a text; blank becomes null.</summary>
    public static string? Clean(string? text, int max, string name)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return text.Trim().Length <= max ? text.Trim() : throw new DomainException($"The {name} can have up to {max} characters.");
    }
}
