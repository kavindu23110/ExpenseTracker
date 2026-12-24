using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Application.Models;

/// <summary>An organization's own settings; Built lists the parts that can be turned on.</summary>
public sealed record OrganizationSettingsDto(IReadOnlyList<string> On, IReadOnlyList<string> Built, IReadOnlyDictionary<string, string?> OutsidePlan, decimal? ApprovalLimit, string? Address, string? Phone, string? RegistrationNumber, string? TaxNumber);

/// <summary>The parts to have on; the others are turned off.</summary>
public sealed record SetPartsRequest(IReadOnlyList<string>? On);

/// <summary>The approval limit, and the details printed on vouchers and reports.</summary>
public sealed record SaveOrganizationSettingsRequest(decimal? ApprovalLimit, string? Address, string? Phone, string? RegistrationNumber, string? TaxNumber);

/// <summary>A member's part in approvals.</summary>
public sealed record SetRoleRequest(MemberRole Role);

/// <summary>What only an organization records about a bill.</summary>
public sealed record BillRecordDto(BillStatus Status, PaidFrom? PaidFrom, string? EnteredBy, DateTimeOffset? EnteredOn, string? DecidedBy, DateTimeOffset? DecidedOn, string? RejectedReason, bool CanDecide,
    int? CashBoxId, int? AdvanceId, string? CashBox, int? VoucherNo, bool HasSeveralPayments, decimal Refunded, string? Recipient, string? Note,
    decimal Unpaid, BillExtrasDto Extra, int? SubscriptionId, IReadOnlyList<BillPaymentDto> Payments, IReadOnlyList<AttachmentDto> Files)
{
    /// <summary>Maps a bill for the member looking at it.</summary>
    public static BillRecordDto From(Bill b, bool canDecide, IReadOnlyDictionary<int, string> boxes, IEnumerable<AttachmentInfo> files) => new(b.Status, b.MainPayment?.From ?? b.PaidFrom, b.EnteredBy, b.EnteredOn, b.DecidedBy, b.DecidedOn, b.RejectedReason, canDecide,
        b.MainPayment?.CashBoxId, b.MainPayment?.AdvanceId, b.Payments.Any(p => p.CashBoxId is not null) ? string.Join(", ", b.Payments.Select(p => p.CashBoxId).OfType<int>().Distinct().Select(id => boxes[id])) : null,
        b.MainPayment?.VoucherNo, b.Payments.Count > 1, b.Refunded, b.Recipient, b.Note, b.Unpaid, BillExtrasDto.From(b.Extras), b.SubscriptionId,
        b.Payments.OrderBy(p => p.Date).ThenBy(p => p.Id).Select(p => new BillPaymentDto(p.Id, p.Date.ToString("yyyy-MM-dd"), p.Amount, p.From, p.CashBoxId is { } id ? boxes[id] : null, p.VoucherNo)).ToList(),
        files.Where(f => f.BillId == b.Id).Select(f => new AttachmentDto(f.Id, f.FileName, f.ContentType, f.By)).ToList());
}

/// <summary>A bill waiting for a decision.</summary>
public sealed record WaitingBillDto(int Id, string Merchant, string Category, string Date, decimal Amount, string? EnteredBy, DateTimeOffset? EnteredOn, bool CanDecide);

/// <summary>A bill in the bin.</summary>
public sealed record DeletedBillDto(int Id, string Merchant, string Date, decimal Amount, string? DeletedBy, DateTimeOffset DeletedOn);

/// <summary>One line of a bill's history.</summary>
public sealed record BillChangeDto(string? By, DateTimeOffset On, string Action, string? Details);

/// <summary>Approves the bill as the approver saw it; another amount means it changed in between.</summary>
public sealed record ApproveBillRequest(decimal Amount);

/// <summary>Rejects a bill, with the reason.</summary>
public sealed record RejectBillRequest(string? Reason);
