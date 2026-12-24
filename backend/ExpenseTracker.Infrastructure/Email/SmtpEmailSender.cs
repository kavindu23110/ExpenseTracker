using System.Net;
using System.Net.Mail;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using Microsoft.Extensions.Logging;

namespace ExpenseTracker.Infrastructure.Email;

/// <inheritdoc />
public sealed class SmtpEmailSender(ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    /// <inheritdoc />
    public async Task SendAsync(EmailAccount from, string to, string subject, string text, CancellationToken ct)
    {
        using var client = new SmtpClient(from.Host, from.Port)
        {
            // The password only travels unencrypted to a server on this machine.
            EnableSsl = !new UriBuilder("smtp", from.Host).Uri.IsLoopback,
            Credentials = new NetworkCredential(from.Address, from.Password),
        };
        using var message = new MailMessage(new MailAddress(from.Address, "Expense tracker"), new MailAddress(to)) { Subject = subject, Body = text };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Patience);
        try
        {
            await client.SendMailAsync(message, limit.Token);
        }
        catch (Exception e) when (e is SmtpException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning(e, "An email could not be sent.");
            throw new DomainException("The email could not be sent. Check the mail server, port, address and password under Settings.");
        }
    }
}
