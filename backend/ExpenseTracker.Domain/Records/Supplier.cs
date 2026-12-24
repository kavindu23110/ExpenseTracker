using ExpenseTracker.Domain.Organizations;

namespace ExpenseTracker.Domain.Records;

/// <summary>The details of a shop an organization buys from.</summary>
public sealed class Supplier
{
    public const int MaxEmailLength = 254;

    private Supplier() { Shop = string.Empty; }

    /// <summary>Starts the details of a shop.</summary>
    public Supplier(string shop) => Shop = shop;

    public int Id { get; private set; }
    public string Shop { get; private set; }
    public string? TaxNumber { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? Address { get; private set; }

    /// <summary>Changes the details; blank clears one.</summary>
    public void Change(string? taxNumber, string? phone, string? email, string? address)
    {
        email = OrganizationSettings.Clean(email, MaxEmailLength, "email address");
        if (email is not null && (!email.Contains('@') || email.Contains(' '))) throw new DomainException("Enter a valid email address.");
        (TaxNumber, Phone, Email, Address) = (OrganizationSettings.Clean(taxNumber, OrganizationSettings.MaxShortLength, "tax number"), OrganizationSettings.Clean(phone, OrganizationSettings.MaxShortLength, "phone number"),
            email, OrganizationSettings.Clean(address, OrganizationSettings.MaxAddressLength, "address"));
    }

    /// <summary>Moves the details to the shop this one was merged into.</summary>
    public void Follow(string shop) => Shop = shop;

    /// <summary>Fills in what is blank here from a shop that was merged into this one.</summary>
    public void FillFrom(Supplier other) => (TaxNumber, Phone, Email, Address) = (TaxNumber ?? other.TaxNumber, Phone ?? other.Phone, Email ?? other.Email, Address ?? other.Address);
}
