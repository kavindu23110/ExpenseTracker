namespace ExpenseTracker.Domain.Bills;

/// <summary>What an organization can also record about a bill, each when its part is turned on.</summary>
/// <param name="DueOn">Set for a supplier bill that is paid later.</param>
/// <param name="Tax">The tax inside the total.</param>
/// <param name="AccountCode">Used instead of the category's own code.</param>
/// <param name="Rate">Rupees for one unit of the original currency.</param>
public sealed record BillExtras(DateOnly? DueOn = null, string? BillNo = null, decimal? Tax = null, int? ProjectId = null, string? AccountCode = null, string? Currency = null, decimal? ForeignAmount = null, decimal? Rate = null)
{
    public const int MaxBillNoLength = 100;
    public const int MaxCodeLength = 30;

    /// <summary>The same, tidied up; refuses what makes no sense.</summary>
    public BillExtras Check(decimal amount)
    {
        static string? Clean(string? text, int max, string name) => string.IsNullOrWhiteSpace(text) ? null : text.Trim().Length <= max ? text.Trim() : throw new DomainException($"The {name} can have up to {max} characters.");
        if (Tax < 0 || Tax > amount) throw new DomainException("The tax must be between zero and the total.");
        var currency = Clean(Currency, 3, "currency")?.ToUpperInvariant();
        if (currency is null) return this with { BillNo = Clean(BillNo, MaxBillNoLength, "bill number"), Tax = Tax is { } t ? Money.Round(t) : null, AccountCode = Clean(AccountCode, MaxCodeLength, "account code"), Currency = null, ForeignAmount = null, Rate = null };
        CheckCurrency(currency, Rate);
        if (ForeignAmount is not > 0) throw new DomainException("Enter the amount in the original currency.");
        return this with
        {
            BillNo = Clean(BillNo, MaxBillNoLength, "bill number"), Tax = Tax is { } tax ? Money.Round(tax) : null, AccountCode = Clean(AccountCode, MaxCodeLength, "account code"),
            Currency = currency, ForeignAmount = Money.Round(ForeignAmount.Value), Rate = Math.Round(Rate!.Value, 6),
        };
    }

    /// <summary>Refuses a currency that is not a three-letter code with a rate.</summary>
    public static void CheckCurrency(string currency, decimal? rate)
    {
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetterUpper) || currency == "LKR") throw new DomainException("Enter the currency as three letters, such as USD.");
        if (rate is not > 0) throw new DomainException("Enter the exchange rate.");
    }
}
