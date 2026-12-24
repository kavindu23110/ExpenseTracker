namespace ExpenseTracker.Application.Ports;

/// <summary>Who pays; asked for by the card company and not kept here.</summary>
public sealed record CardPayer(string? FirstName, string? LastName, string? Email, string? Phone, string? Address, string? City);

/// <summary>Where the browser goes to pay, and what it sends there.</summary>
public sealed record CardCheckout(string Url, IReadOnlyDictionary<string, string> Fields);

/// <summary>What the card company says happened.</summary>
public enum CardResult { Pending, Paid, Failed, ChargedBack }

/// <summary>A message that really came from the card company.</summary>
public sealed record CardMessage(string Reference, string PaymentId, decimal Amount, string Currency, CardResult Result);

/// <summary>The company that takes card payments on its own pages, so card details never come here.</summary>
public interface ICardPayments
{
    /// <summary>True when the keys are set up on the server.</summary>
    bool IsReady { get; }

    /// <summary>Prepares a payment in rupees.</summary>
    CardCheckout Start(string reference, string item, decimal amount, CardPayer payer);

    /// <summary>Checks the signature of a message; null when it is forged or not for this account.</summary>
    CardMessage? Read(IReadOnlyDictionary<string, string> message);
}
