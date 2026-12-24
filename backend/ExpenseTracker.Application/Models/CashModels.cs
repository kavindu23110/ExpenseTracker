using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Cash;

namespace ExpenseTracker.Application.Models;

/// <summary>A cash box as its holder and approvers see it. CanManage is true for the owner and the holder; SinceTopUp is the spending since the last top-up.</summary>
public sealed record CashBoxDto(int Id, string Name, string Holder, decimal FixedAmount, decimal? ApprovalLimit, decimal? LowAt, bool IsClosed, decimal Balance, bool IsLow, decimal Waiting,
    bool HasOpening, bool CanManage, string? HandoverTo, CashCountDto? HandoverCount, CashCountDto? LastCount, IReadOnlyList<CashLineDto> SinceTopUp);

/// <summary>A count of a box's cash.</summary>
public sealed record CashCountDto(string Date, string By, decimal Expected, decimal Counted, decimal Difference, string? Reason)
{
    /// <summary>Maps from the domain.</summary>
    public static CashCountDto? From(CashCount? c) => c is null ? null : new(c.Date.ToString("yyyy-MM-dd"), c.By, c.Expected, c.Counted, c.Difference, c.Reason);
}

/// <summary>An advance with what was spent from it.</summary>
public sealed record CashAdvanceDto(int Id, int BoxId, string Box, string Member, string Purpose, string Date, decimal Amount, decimal Spent, decimal Waiting, string? SettledOn, bool CanManage);

/// <summary>A request for more cash.</summary>
public sealed record TopUpRequestDto(int Id, int BoxId, string Box, decimal Amount, string? Note, string By, DateTimeOffset AskedOn, decimal Balance, bool CanDecide, bool IsMine);

/// <summary>What a member still has to get back; below zero when they got too much.</summary>
public sealed record MemberOwedDto(string Member, decimal Amount);

/// <summary>The petty cash page, with only what the member may see. PaysFromBank is true for whoever may record money paid back from the bank.</summary>
public sealed record CashPageDto(IReadOnlyList<CashBoxDto> Boxes, IReadOnlyList<CashAdvanceDto> Advances, IReadOnlyList<TopUpRequestDto> Requests, IReadOnlyList<MemberOwedDto> Owed, bool PaysFromBank);

/// <summary>A box or open advance to pick while entering a bill; never its balance.</summary>
public sealed record CashOptionDto(int Id, string Name);

/// <summary>The open boxes, and the advances this member can add receipts to.</summary>
public sealed record CashOptionsDto(IReadOnlyList<CashOptionDto> Boxes, IReadOnlyList<CashOptionDto> Advances);

/// <summary>One line of a box's report.</summary>
public sealed record CashLineDto(string Date, string Text, string? Note, string? By, int? Voucher, decimal Amount, decimal Balance, int? BillId, int? MovementId, bool CanReverse);

/// <summary>A voucher number that is not in the report's totals, and why.</summary>
public sealed record OtherVoucherDto(int Voucher, string State);

/// <summary>A box's report for a period.</summary>
public sealed record CashReportDto(string Box, string? From, string? To, decimal Opening, decimal MoneyIn, decimal MoneyOut, decimal Closing, IReadOnlyList<CashLineDto> Lines, IReadOnlyList<OtherVoucherDto> OtherVouchers);

/// <summary>A new box, or changes to one; the holder is only read for a new box.</summary>
public sealed record SaveCashBoxRequest(string? Name, string? Holder, decimal FixedAmount, decimal? ApprovalLimit, decimal? LowAt);

/// <summary>Opening cash, a top-up or money returned to the bank.</summary>
public sealed record CashMoneyRequest(CashMovementKind Kind, decimal Amount, string? Date, string? Note);

/// <summary>Cash moved to another box.</summary>
public sealed record CashTransferRequest(int ToBoxId, decimal Amount, string? Date, string? Note);

/// <summary>The cash found in a box; a difference needs a reason.</summary>
public sealed record CashCountRequest(decimal Counted, string? Reason);

/// <summary>The member to hand a box to.</summary>
public sealed record HandoverRequest(string? To);

/// <summary>The counted amount as the new holder saw it.</summary>
public sealed record ConfirmHandoverRequest(decimal Counted);

/// <summary>A reason, for undoing or refusing something.</summary>
public sealed record ReasonRequest(string? Reason);

/// <summary>Cash given to a member to spend.</summary>
public sealed record AdvanceRequest(string? Member, decimal Amount, string? Date, string? Purpose);

/// <summary>The change handed in with the receipts.</summary>
public sealed record SettleAdvanceRequest(decimal Returned);

/// <summary>Money given back to a member; a blank box means from the bank.</summary>
public sealed record PayBackRequest(string? Member, decimal Amount, int? BoxId, string? Date);

/// <summary>A holder asking for more cash.</summary>
public sealed record AskTopUpRequest(decimal Amount, string? Note);

/// <summary>Money a shop gave back; blank From when it is not known where the bill was paid from.</summary>
public sealed record RefundRequest(decimal Amount, string? Date, PaidFrom? To, int? CashBoxId);
