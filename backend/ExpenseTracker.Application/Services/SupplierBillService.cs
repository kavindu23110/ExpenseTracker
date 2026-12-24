using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.Records;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Application.Services;

/// <summary>Paying supplier bills, credit notes and the extra files of a bill.</summary>
public sealed class SupplierBillService(IBillRepository bills, IStore<Bill> store, IStore<Attachment> files, IStore<Subscription> subscriptions, PettyCashService cash, OrganizationRecords records, CurrentMember member, ITodayProvider today, TimeProvider clock, IOptions<BillOptions> options)
{
    // More than this and the reminder only counts them.
    private const int MaxNamed = 3;

    /// <summary>What still has to be paid, first due first.</summary>
    public async Task<IReadOnlyList<UnpaidBillDto>> UnpaidAsync(CancellationToken ct) =>
        (await bills.GetAllAsync(ct)).Where(b => b.Unpaid > 0).OrderBy(b => b.DueOn).ThenBy(b => b.Id)
            .Select(b => new UnpaidBillDto(b.Id, b.Merchant, b.BillNo, Day(b.Date), Day(b.DueOn!.Value), b.Amount, b.Unpaid, Age(b.DueOn.Value, today.Today))).ToList();

    /// <summary>How long a bill has been due.</summary>
    public static string Age(DateOnly due, DateOnly today) => (today.DayNumber - due.DayNumber) switch { <= 0 => "notDue", <= 30 => "to30", <= 60 => "to60", _ => "older" };

    /// <summary>Other bills of the same supplier with the same invoice number, whatever their date and total.</summary>
    public async Task<IReadOnlyList<SameInvoiceDto>> SameInvoiceAsync(string? shop, string? billNo, int? except, CancellationToken ct)
    {
        static bool Same(string? a, string? b) => !string.IsNullOrWhiteSpace(a) && string.Equals(a.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
        return (await bills.GetRecordsAsync(ct)).Where(b => b.Id != except && Same(b.Merchant, shop) && Same(b.BillNo, billNo)).Select(b => new SameInvoiceDto(b.Id, Day(b.Date), b.Amount)).ToList();
    }

    /// <summary>Records a payment; false when there is no such bill.</summary>
    public async Task<bool> PayAsync(int id, PayBillAmountRequest r, CancellationToken ct)
    {
        if (await FindAsync(id, ct) is not { } bill) return false;
        var source = await cash.ChooseAsync(r.From, r.CashBoxId, null, bill.PaidBy, null, ct) ?? throw new DomainException("Choose where the money came from.");
        // Paying a bill in cash must not go around the box's own limit.
        if (source.CashBoxId is not null && r.Amount > await cash.LimitAsync(source, ct) && !member.CanApprove) throw new DomainException("This is above the box's limit. Ask the owner or an approver to record it.");
        bill.Pay(r.Amount, ParseDay(r.Date), source);
        await cash.RequireCashAsync(bill, ct);
        await store.SaveAsync(ct);
        return true;
    }

    /// <summary>Takes back a payment recorded by mistake; false when there is no such bill.</summary>
    public async Task<bool> RemovePaymentAsync(int id, int paymentId, CancellationToken ct)
    {
        if (await FindAsync(id, ct) is not { } bill) return false;
        bill.RemovePayment(paymentId);
        await store.SaveAsync(ct);
        return true;
    }

    /// <summary>Records a credit note; false when there is no such bill.</summary>
    public async Task<bool> CreditAsync(int id, CreditNoteRequest r, CancellationToken ct)
    {
        if (await FindAsync(id, ct) is not { } bill) return false;
        bill.Credit(r.Amount, ParseDay(r.Date), r.Number);
        await store.SaveAsync(ct);
        return true;
    }

    /// <summary>Keeps an extra file with a bill or a subscription; false when there is no such record.</summary>
    public async Task<bool> AddFileAsync(int? billId, int? subscriptionId, UploadedFile file, CancellationToken ct)
    {
        if (billId is { } b ? await bills.FindAsync(b, ct) is null : await subscriptions.FindAsync(subscriptionId!.Value, ct) is null) return false;
        var type = UploadGuard.Check(file, options.Value);
        if ((await bills.GetAttachmentsAsync(ct)).Count(a => a.BillId == billId && a.SubscriptionId == subscriptionId) >= Attachment.MaxPerRecord) throw new DomainException($"Up to {Attachment.MaxPerRecord} extra files can be kept here.");
        files.Add(new Attachment(billId, subscriptionId, file.FileName, type, file.Data, member.Name, clock.GetUtcNow()));
        await files.SaveAsync(ct);
        return true;
    }

    /// <summary>An extra file with its contents; null when it is not there or its bill is in the bin.</summary>
    public async Task<Attachment?> FileAsync(int id, CancellationToken ct) =>
        await files.FindAsync(id, ct) is { } file && (file.BillId is not { } billId || await bills.FindAsync(billId, ct) is not null) ? file : null;

    /// <summary>Deletes an extra file; false when it is not there.</summary>
    public async Task<bool> RemoveFileAsync(int id, bool ofBill, CancellationToken ct)
    {
        if (await FileAsync(id, ct) is not { } file || file.BillId is not null != ofBill) return false;
        files.Remove(file);
        await files.SaveAsync(ct);
        return true;
    }

    /// <summary>Supplier bills due soon or overdue, for the reminders.</summary>
    public async Task<IReadOnlyList<string>> DueAsync(CancellationToken ct)
    {
        if (!await records.HasAsync(OrganizationPart.SupplierBills, ct)) return [];
        var soon = today.Today.AddDays(options.Value.ReminderDays);
        var due = (await UnpaidAsync(ct)).Where(b => DateOnly.Parse(b.DueOn) <= soon).ToList();
        if (due.Count > MaxNamed)
        {
            var late = due.Where(b => b.Age != "notDue").ToList();
            return new[] { (Bills: late, Text: "overdue"), (Bills: due.Except(late).ToList(), Text: "due soon") }.Where(g => g.Bills.Count > 0)
                .Select(g => $"{g.Bills.Count} {(g.Bills.Count == 1 ? "bill is" : "bills are")} {g.Text}: Rs {g.Bills.Sum(b => b.Unpaid):N0}.").ToList();
        }

        return due.Select(b => $"{b.Supplier}: Rs {b.Unpaid:N0} {(b.Age == "notDue" ? "is due on" : "was due on")} {b.DueOn}.").ToList();
    }

    private async Task<Bill?> FindAsync(int id, CancellationToken ct) => await store.FindAsync(id, ct) is { DeletedOn: null } bill ? bill : null;

    private DateOnly ParseDay(string? date)
    {
        var day = ParseDay(date, "Enter the date.");
        return day <= today.Today ? day : throw new DomainException("The date can't be in the future.");
    }

    /// <summary>Reads a date sent by the pages.</summary>
    public static DateOnly ParseDay(string? date, string message) => DateOnly.TryParseExact(date?.Trim(), "yyyy-MM-dd", out var day) ? day : throw new DomainException(message);

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd");
}
