using System.Text.Json.Serialization;
using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Domain.Records;

/// <summary>The accounts an accounting file needs besides the categories. Stored as numbers, so keep them.</summary>
[JsonConverter(typeof(CamelCaseEnum<AccountKind>))]
public enum AccountKind
{
    Bank = 1,
    PettyCash = 2,
    OwedToMembers = 3,
    OwedToSuppliers = 4,
    Tax = 5,
    Advances = 6,
    CashDifferences = 7,
    NotRecorded = 8,
}

/// <summary>The code of a category or of another account in the accounting software.</summary>
public sealed class Account
{
    private Account() { Code = string.Empty; }

    /// <summary>Gives a category, or one of the other accounts, a code.</summary>
    public Account(string? category, AccountKind? kind, string code)
    {
        if (category is null == kind is null) throw new ArgumentException("A code belongs to a category or another account.");
        (Category, Kind, Code) = (category, kind, string.Empty);
        ChangeCode(code);
    }

    public int Id { get; private set; }
    public string? Category { get; private set; }
    public AccountKind? Kind { get; private set; }
    public string Code { get; private set; }

    /// <summary>Changes the code.</summary>
    public void ChangeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > BillExtras.MaxCodeLength) throw new DomainException($"An account code can have up to {BillExtras.MaxCodeLength} characters.");
        Code = code.Trim();
    }
}
