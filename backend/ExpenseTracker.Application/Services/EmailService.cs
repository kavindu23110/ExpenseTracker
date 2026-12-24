using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Application.Services;

/// <summary>The email account entered in the app, and sending from it.</summary>
public sealed class EmailService(IStore<EmailConfig> configs, ISecretProtector protector, IEmailSender sender, BrandingService branding, CurrentOrganization organization)
{
    /// <summary>The saved account without its password; null when there is none.</summary>
    public async Task<EmailSettingsDto> GetSettingsAsync(CancellationToken ct) =>
        await FindAsync(ct) is { } c ? new EmailSettingsDto(true, c.Host, c.Port, c.Address, c.SiteAddress) : new EmailSettingsDto(false, null, null, null, null);

    /// <summary>Saves the account; a blank password keeps the current one while the account stays the same.</summary>
    public async Task SaveAsync(SaveEmailConfigRequest r, CancellationToken ct)
    {
        var host = r.Host?.Trim() ?? "";
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown) throw new DomainException("Enter the mail server, such as smtp.gmail.com.");
        if (r.Port is not (> 0 and <= 65535)) throw new DomainException("Enter the mail server's port, usually 587.");
        var address = Invite.CleanEmail(r.Address);
        var config = await FindAsync(ct);
        // Never hand the saved password to a different server or account.
        if (string.IsNullOrEmpty(r.Password) && (config is null || config.Host != host || config.Port != r.Port || config.Address != address)) throw new DomainException("Enter the password for this email account.");
        var added = config is null;
        config ??= new EmailConfig();
        config.ChangeSite(r.Site);
        if (added) configs.Add(config);
        (config.Host, config.Port, config.Address) = (host, r.Port.Value, address);
        if (!string.IsNullOrEmpty(r.Password)) config.Password = protector.Protect(r.Password);
        await configs.SaveAsync(ct);
    }

    /// <summary>Forgets the account.</summary>
    public async Task ClearAsync(CancellationToken ct)
    {
        if (await FindAsync(ct) is not { } config) return;
        configs.Remove(config);
        await configs.SaveAsync(ct);
    }

    /// <summary>Sends a test email from the account to itself.</summary>
    public async Task SendTestAsync(CancellationToken ct)
    {
        var account = await AccountAsync(ct);
        await sender.SendAsync(account, account.Address, $"{account.SenderName} test", $"Email from {account.SenderName} is working.", ct);
    }

    /// <summary>Sends an email from the saved account.</summary>
    public async Task SendAsync(string to, string subject, string text, CancellationToken ct) => await sender.SendAsync(await AccountAsync(ct), to, subject, text, ct);

    /// <summary>A link into the app. The secret goes after the #, so browsers never send it to a server or proxy log.</summary>
    public async Task<string> LinkAsync(string kind, string token, CancellationToken ct) =>
        await FindAsync(ct) is { } config ? $"{config.SiteAddress}/#{kind}={LinkToken.InLink(organization.Info.Id, token)}" : throw new DomainException(NotSetUp);

    private const string NotSetUp = "Set up the email account under Settings first.";

    private async Task<EmailAccount> AccountAsync(CancellationToken ct)
    {
        var config = await FindAsync(ct) ?? throw new DomainException(NotSetUp);
        var password = protector.Unprotect(config.Password) ?? throw new DomainException("The saved email password can no longer be read. Enter it again under Settings.");
        return new EmailAccount(config.Host, config.Port, config.Address, (await branding.GetAsync(ct)).Name, password);
    }

    private Task<EmailConfig?> FindAsync(CancellationToken ct) => configs.FindAsync(EmailConfig.SingleId, ct);
}
