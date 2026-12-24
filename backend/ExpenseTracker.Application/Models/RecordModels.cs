using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Records;

namespace ExpenseTracker.Application.Models;

/// <summary>What an organization can also record about a bill; parts that are off are ignored.</summary>
public sealed record BillExtrasDto(string? DueOn = null, string? BillNo = null, decimal? Tax = null, int? ProjectId = null, string? AccountCode = null, string? Currency = null, decimal? ForeignAmount = null, decimal? Rate = null)
{
    /// <summary>Maps from the domain.</summary>
    public static BillExtrasDto From(BillExtras e) => new(e.DueOn?.ToString("yyyy-MM-dd"), e.BillNo, e.Tax, e.ProjectId, e.AccountCode, e.Currency, e.ForeignAmount, e.Rate);
}

/// <summary>A payment of a bill; below zero for a refund.</summary>
public sealed record BillPaymentDto(int Id, string Date, decimal Amount, PaidFrom From, string? CashBox, int? VoucherNo);

/// <summary>An extra file, without its contents.</summary>
public sealed record AttachmentDto(int Id, string FileName, string ContentType, string? By);

/// <summary>A payment to a supplier.</summary>
public sealed record PayBillAmountRequest(decimal Amount, string? Date, PaidFrom From, int? CashBoxId);

/// <summary>A credit note from a supplier.</summary>
public sealed record CreditNoteRequest(decimal Amount, string? Date, string? Number);

/// <summary>A saved bill with the same invoice number.</summary>
public sealed record SameInvoiceDto(int Id, string Date, decimal Amount);

/// <summary>A bill that still has to be paid. Age is notDue, to30, to60 or older.</summary>
public sealed record UnpaidBillDto(int Id, string Supplier, string? BillNo, string Date, string DueOn, decimal Amount, decimal Unpaid, string Age);

/// <summary>A project with what was spent on it, and what its budget is about.</summary>
public sealed record ProjectDto(int Id, string Name, decimal? Budget, bool IsMonthly, bool IsHidden, decimal Spent, decimal Total);

/// <summary>A new project, or changes to one.</summary>
public sealed record SaveProjectRequest(string? Name, decimal? Budget, bool IsMonthly, bool IsHidden);

/// <summary>A supplier's details; Bills counts the bills from that shop.</summary>
public sealed record SupplierDto(string Shop, int Bills, decimal Total, decimal Unpaid, string? TaxNumber, string? Phone, string? Email, string? Address);

/// <summary>Changes to a supplier's details.</summary>
public sealed record SaveSupplierRequest(string? Shop, string? TaxNumber, string? Phone, string? Email, string? Address);

/// <summary>An account with its code; Category or Kind says which.</summary>
public sealed record AccountDto(string? Category, AccountKind? Kind, string? Code);

/// <summary>Every account code; a blank one is removed.</summary>
public sealed record SaveAccountsRequest(IReadOnlyList<AccountDto>? Accounts);

/// <summary>A bill a subscription added.</summary>
public sealed record SubscriptionBillDto(int Id, string Date, decimal Amount);

/// <summary>A tracked subscription.</summary>
public sealed record TrackedSubscriptionDto(int Id, string Name, string Supplier, string Category, decimal Cost, string? Currency, decimal? Rate, RenewalCycle Cycle, string RenewsOn, int? NoticeDays, string? CancelBy, string? Responsible,
    int? Users, string? Note, bool ChargedAutomatically, string? CancelledOn, decimal MonthlyCost, decimal YearlyCost, IReadOnlyList<SubscriptionBillDto> Bills, IReadOnlyList<AttachmentDto> Files);

/// <summary>The subscriptions page. Suggestions are monthly charges not tracked yet.</summary>
public sealed record SubscriptionPageDto(decimal MonthlyCost, decimal YearlyCost, IReadOnlyList<TrackedSubscriptionDto> Subscriptions, IReadOnlyList<SubscriptionDto> Suggestions);

/// <summary>A new subscription, or changes to one.</summary>
public sealed record SaveSubscriptionRequest(string? Name, string? Supplier, string? Category, decimal Cost, string? Currency, decimal? Rate, RenewalCycle Cycle, string? RenewsOn, int? NoticeDays, string? Responsible, int? Users, string? Note, bool ChargedAutomatically);

/// <summary>A report's column; money is lined up and added at the bottom.</summary>
public sealed record ReportColumnDto(string Name, bool IsMoney = false);

/// <summary>A report as a table; Total is empty when adding up makes no sense.</summary>
public sealed record ReportDto(string Title, IReadOnlyList<ReportColumnDto> Columns, IReadOnlyList<object?[]> Rows, IReadOnlyList<object?>? Total);
