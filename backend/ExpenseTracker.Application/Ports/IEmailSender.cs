namespace ExpenseTracker.Application.Ports;

/// <summary>The account emails are sent from.</summary>
public sealed record EmailAccount(string Host, int Port, string Address, string SenderName, string Password);

/// <summary>Sends plain text emails.</summary>
public interface IEmailSender
{
    /// <summary>Sends one email; a refusal is reported as a domain error.</summary>
    Task SendAsync(EmailAccount from, string to, string subject, string text, CancellationToken ct);
}
