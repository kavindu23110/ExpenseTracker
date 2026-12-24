using System.Threading.Channels;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Household;
using Microsoft.Extensions.Logging;

namespace ExpenseTracker.Application.Services;

/// <summary>News about a bill's approval, waiting to be sent.</summary>
public sealed record ApprovalNotice(OrganizationInfo Organization, int BillId, bool IsDecision);

/// <summary>News on its way to approvers and to whoever entered a bill, sent in the background so nobody waits for a mail server.</summary>
public sealed class ApprovalNotices
{
    // Past this many waiting, more are dropped; the app itself still shows them.
    private readonly Channel<ApprovalNotice> queue = Channel.CreateBounded<ApprovalNotice>(new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <summary>A bill started waiting.</summary>
    public void Waiting(OrganizationInfo organization, int billId) => queue.Writer.TryWrite(new(organization, billId, false));

    /// <summary>A bill was approved or rejected.</summary>
    public void Decided(OrganizationInfo organization, int billId) => queue.Writer.TryWrite(new(organization, billId, true));

    /// <summary>Everything as it comes in.</summary>
    public IAsyncEnumerable<ApprovalNotice> ReadAsync(CancellationToken ct) => queue.Reader.ReadAllAsync(ct);
}

/// <summary>Tells people about approvals by email and WhatsApp, where those are set up.</summary>
public sealed class ApprovalNoticeService(IBillRepository bills, IStore<AppUser> users, EmailService email, WhatsAppConfigService whatsAppConfig, IWhatsAppClient whatsApp, ILogger<ApprovalNoticeService> logger)
{
    /// <summary>Sends one piece of news, unless the bill changed again in the meantime.</summary>
    public async Task SendAsync(ApprovalNotice notice, CancellationToken ct)
    {
        if (await bills.FindAsync(notice.BillId, ct) is not { } bill || (bill.Status == BillStatus.Waiting) == notice.IsDecision) return;
        var members = await users.ListAsync(ct);
        var what = $"Rs {bill.Amount:N2} at {bill.Merchant} on {bill.Date:yyyy-MM-dd}";
        var enteredIt = members.Where(m => Same(m.Name, bill.EnteredBy)).ToList();
        if (!notice.IsDecision)
            await TellAsync(members.Where(m => m.CanApprove).Except(enteredIt), "A bill needs your approval", $"{bill.EnteredBy ?? "Someone"} entered a bill of {what}. It counts once it is approved.", ct);
        else if (!Same(bill.DecidedBy, bill.EnteredBy))
            await TellAsync(enteredIt, bill.Status == BillStatus.Rejected ? "Your bill was rejected" : "Your bill was approved",
                $"{bill.DecidedBy} {(bill.Status == BillStatus.Rejected ? "rejected" : "approved")} your bill of {what}.{(bill.RejectedReason is { } reason ? $" Reason: {reason}" : "")}", ct);
    }

    private async Task TellAsync(IEnumerable<AppUser> people, string subject, string text, CancellationToken ct)
    {
        var settings = await email.GetSettingsAsync(ct);
        var phones = (await whatsAppConfig.GetAsync(ct)).IsConfigured;
        if (!string.IsNullOrEmpty(settings.Site)) text += $"\n\nOpen the app: {settings.Site}/#expenses";
        foreach (var person in people)
        {
            if (settings.Configured && person.Email is { } address) await TryAsync(() => email.SendAsync(address, subject, text, ct));
            if (phones && person.WhatsAppNumber is { } number) await TryAsync(() => whatsApp.SendTextAsync(number, $"{subject}\n{text}", ct));
        }
    }

    private async Task TryAsync(Func<Task> send)
    {
        try { await send(); }
        catch (Exception e) when (e is not OperationCanceledException) { logger.LogWarning(e, "News about an approval could not be sent."); }
    }

    private static bool Same(string? a, string? b) => a is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
