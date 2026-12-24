using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ExpenseTracker.Application.Ports;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Infrastructure.Payments;

/// <summary>Server settings for PayHere. Keep the secret out of the code and the database.</summary>
public sealed class PayHereOptions
{
    public const string Section = "PayHere";
    public const string PretendPath = "/api/payments/pretend";

    public string? MerchantId { get; set; }

    /// <summary>The secret PayHere gives for this site's domain.</summary>
    public string? MerchantSecret { get; set; }

    /// <summary>The address people open this site at, which PayHere has to be able to reach.</summary>
    public string? Site { get; set; }

    /// <summary>True for PayHere's test site, where no money moves.</summary>
    public bool Sandbox { get; set; } = true;

    /// <summary>True to pay on a pretend page. Only a developer's computer has that page.</summary>
    public bool Pretend { get; set; }
}

/// <summary>Card payments on PayHere's own page (support.payhere.lk, Checkout API).</summary>
public sealed class PayHerePayments(IOptions<PayHereOptions> options) : ICardPayments
{
    private const string Currency = "LKR";
    private readonly PayHereOptions o = options.Value;

    /// <inheritdoc />
    public bool IsReady => !string.IsNullOrWhiteSpace(o.MerchantId) && !string.IsNullOrWhiteSpace(o.MerchantSecret) && Uri.TryCreate(o.Site, UriKind.Absolute, out _);

    /// <inheritdoc />
    public CardCheckout Start(string reference, string item, decimal amount, CardPayer payer)
    {
        var (site, price) = (o.Site!.TrimEnd('/'), amount.ToString("0.00", CultureInfo.InvariantCulture));
        return new(o.Pretend ? PayHereOptions.PretendPath : o.Sandbox ? "https://sandbox.payhere.lk/pay/checkout" : "https://www.payhere.lk/pay/checkout", new Dictionary<string, string>
        {
            ["merchant_id"] = o.MerchantId!,
            ["return_url"] = $"{site}/#settings/plan",
            ["cancel_url"] = $"{site}/#settings/plan",
            ["notify_url"] = $"{site}/api/payments/payhere",
            ["order_id"] = reference,
            ["items"] = item,
            ["currency"] = Currency,
            ["amount"] = price,
            ["first_name"] = payer.FirstName!.Trim(),
            ["last_name"] = payer.LastName!.Trim(),
            ["email"] = payer.Email!,
            ["phone"] = payer.Phone!.Trim(),
            ["address"] = payer.Address!.Trim(),
            ["city"] = payer.City!.Trim(),
            ["country"] = "Sri Lanka",
            ["hash"] = Md5(o.MerchantId + reference + price + Currency + Md5(o.MerchantSecret!)),
        });
    }

    /// <inheritdoc />
    public CardMessage? Read(IReadOnlyDictionary<string, string> message)
    {
        string Get(string name) => message.GetValueOrDefault(name, "");
        if (!IsReady || Get("merchant_id") != o.MerchantId) return null;
        // Signed over the texts exactly as they were sent.
        var expected = Sign(message, o.MerchantSecret!);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(Get("md5sig").ToUpperInvariant()))) return null;
        if (!decimal.TryParse(Get("payhere_amount"), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)) return null;
        CardResult? result = Get("status_code") switch { "2" => CardResult.Paid, "0" => CardResult.Pending, "-1" or "-2" => CardResult.Failed, "-3" => CardResult.ChargedBack, _ => null };
        return result is { } r ? new(Get("order_id"), Get("payment_id"), amount, Get("payhere_currency"), r) : null;
    }

    /// <summary>The signature PayHere puts on a message.</summary>
    public static string Sign(IReadOnlyDictionary<string, string> m, string secret) =>
        Md5(string.Concat(new[] { "merchant_id", "order_id", "payhere_amount", "payhere_currency", "status_code" }.Select(name => m.GetValueOrDefault(name, ""))) + Md5(secret));

    // PayHere's signatures are defined with MD5.
    private static string Md5(string text) => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(text)));
}
