using System.Globalization;
using System.Text;
using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Cash;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;

namespace ExpenseTracker.Application.Services;

/// <summary>An organization's cash boxes: money in and out, counts, advances, paying members back, and the reports.</summary>
/// <remarks>A box is always loaded before the records its balance comes from. Whoever saves second then holds an old copy of the box and is refused.</remarks>
public sealed class PettyCashService(
    IStore<CashBox> boxes,
    IStore<CashMovement> movements,
    IStore<CashAdvance> advances,
    IStore<CashCount> counts,
    IStore<TopUpRequest> requests,
    IStore<AppUser> users,
    IBillRepository bills,
    OrganizationRecords records,
    CurrentMember member,
    ITodayProvider today,
    TimeProvider clock)
{
    private const string NotManager = "Only the owner and the box's holder can do this.";

    // ---- Paying bills from a box ----

    /// <summary>The boxes and advances to pick from while entering a bill.</summary>
    public async Task<CashOptionsDto> OptionsAsync(CancellationToken ct)
    {
        var all = await boxes.ListAsync(ct);
        var open = all.Where(b => !b.IsClosed).OrderBy(b => b.Name).Select(b => new CashOptionDto(b.Id, b.Name)).ToList();
        var mine = (await advances.ListAsync(ct)).Where(a => a.IsOpen && CanUse(a, all)).OrderBy(a => a.Date)
            .Select(a => new CashOptionDto(a.Id, $"{a.Member}, {a.Purpose} (Rs {a.Amount:N0})")).ToList();
        return new(open, mine);
    }

    /// <summary>Checks where a bill's money comes from, and gives it a voucher number when it comes from a new box. Nothing is saved here.</summary>
    public async Task<PaymentSource?> ChooseAsync(PaidFrom? from, int? boxId, int? advanceId, string? paidBy, BillPayment? current, CancellationToken ct)
    {
        if (from is null) return null;
        if (from == PaidFrom.OwnMoney && string.IsNullOrWhiteSpace(paidBy)) throw new DomainException("Choose who paid with their own money.");
        if (from != PaidFrom.PettyCash) return new PaymentSource(from.Value);

        CashAdvance? advance = null;
        if (advanceId is { } id)
        {
            advance = await advances.FindAsync(id, ct) ?? throw new DomainException("That advance does not exist.");
            boxId = advance.BoxId;
        }

        if (current is not null && current.IsFrom(from, boxId, advanceId)) return current.Source;
        await records.RequireAsync(OrganizationPart.PettyCash, "Petty cash is turned off for your organization.", ct);
        var box = boxId is null ? null : await boxes.FindAsync(boxId.Value, ct);
        if (box is null) throw new DomainException("Choose the cash box.");
        if (advance is not null)
        {
            advance.RequireOpen();
            if (!CanUse(advance, [box])) throw new DomainException($"Only {advance.Member}, {box.Holder} and the owner can add receipts to this advance.");
        }

        // A bill that stays in its box keeps its number.
        var voucher = current is { From: PaidFrom.PettyCash } && current.CashBoxId == boxId ? current.VoucherNo : box.TakeVoucher();
        return new PaymentSource(PaidFrom.PettyCash, boxId, advanceId, voucher);
    }

    /// <summary>The amount above which a bill waits: the box's own limit for petty cash. Receipts for an advance never wait, as the cash is already given.</summary>
    public async Task<decimal?> LimitAsync(PaymentSource? source, CancellationToken ct) => source switch
    {
        { AdvanceId: not null } => null,
        { CashBoxId: { } id } => (await boxes.FindAsync(id, ct))?.ApprovalLimit,
        _ => (await records.SettingsAsync(ct)).ApprovalLimit,
    };

    /// <summary>Refuses a bill, or deleting one, that would take more out of a box than it holds.</summary>
    public async Task RequireCashAsync(Bill bill, CancellationToken ct, bool deleting = false)
    {
        foreach (var group in bill.Payments.Where(p => p.CashBoxId is not null && p.AdvanceId is null).GroupBy(p => p.CashBoxId!.Value))
        {
            var box = await RequireBoxAsync(group.Key, ct);
            var ledger = await LedgerAsync(ct);
            var others = ledger.Balance(box.Id, exceptBill: bill.Id);
            var needed = deleting ? 0 : group.Sum(p => p.Amount);
            if (needed <= others - ledger.Balance(box.Id)) continue;
            if (needed > others) throw new DomainException($"There is not enough cash in {box.Name} for this.");
            box.Use();
        }
    }

    /// <summary>Refuses to change what a settled advance was settled with.</summary>
    public async Task RequireOpenAdvanceAsync(Bill bill, CancellationToken ct)
    {
        foreach (var id in bill.Payments.Select(p => p.AdvanceId).OfType<int>().Distinct())
            if (await advances.FindAsync(id, ct) is { IsOpen: false }) throw new DomainException("This bill belongs to an advance that is already settled. Open the advance again first.");
    }

    /// <summary>Where a refund goes: a box the member names, or back to where the bill was paid from.</summary>
    public async Task<PaymentSource?> ChooseRefundAsync(Bill bill, PaidFrom? to, int? boxId, CancellationToken ct)
    {
        await RequireOpenAdvanceAsync(bill, ct);
        if (bill.MainPayment is { AdvanceId: not null } main && main.IsFrom(to, boxId, main.AdvanceId)) return main.Source with { VoucherNo = null };
        if (to is null) return bill.Payments.Count == 0 ? null : throw new DomainException("Choose where the money went.");
        if (to != PaidFrom.PettyCash) return new PaymentSource(to.Value);
        var box = boxId is null ? null : await boxes.FindAsync(boxId.Value, ct);
        if (box is null) throw new DomainException("Choose the cash box.");
        box.Use();
        return new PaymentSource(PaidFrom.PettyCash, box.Id);
    }

    /// <summary>The name of every box.</summary>
    public async Task<IReadOnlyDictionary<int, string>> BoxNamesAsync(CancellationToken ct) => (await boxes.ListAsync(ct)).ToDictionary(b => b.Id, b => b.Name);

    // ---- The page ----

    /// <summary>What the member may see: everything for the owner, approvers and accountants, their own boxes for holders, and their own advances and money for everyone.</summary>
    public async Task<CashPageDto> GetAsync(CancellationToken ct)
    {
        var allBoxes = (await boxes.ListAsync(ct)).OrderBy(b => b.IsClosed).ThenBy(b => b.Name).ToList();
        var saved = await bills.GetRecordsAsync(ct);
        var entries = await movements.ListAsync(ct);
        var allAdvances = await advances.ListAsync(ct);
        var allCounts = (await counts.ListAsync(ct)).OrderByDescending(c => c.Id).ToList();
        var ledger = new CashLedger(entries, allAdvances, saved);
        var waiting = saved.Where(b => b.Status == BillStatus.Waiting).SelectMany(b => b.Payments).ToList();
        var seen = allBoxes.Where(CanSee).ToList();
        var holdsAny = SeesAll || allBoxes.Any(CanManage);

        var boxRows = seen.Select(b =>
        {
            var balance = ledger.Balance(b.Id);
            return new CashBoxDto(b.Id, b.Name, b.Holder, b.FixedAmount, b.ApprovalLimit, b.LowAt, b.IsClosed, balance, !b.IsClosed && balance <= b.LowAt,
                waiting.Where(p => p.CashBoxId == b.Id && p.AdvanceId is null).Sum(p => p.Amount), HasOpening(entries, b.Id), CanManage(b), b.HandoverTo,
                CashCountDto.From(allCounts.FirstOrDefault(c => c.Id == b.HandoverCountId)), CashCountDto.From(allCounts.FirstOrDefault(c => c.BoxId == b.Id)), SpendingSinceTopUp(ledger, entries, allBoxes, b.Id));
        }).ToList();
        var advanceRows = allAdvances.Where(a => !a.IsCancelled && (Is(a.Member) || seen.Any(b => b.Id == a.BoxId))).OrderBy(a => a.SettledOn is not null).ThenByDescending(a => a.Date).ThenByDescending(a => a.Id)
            .Select(a =>
            {
                var box = allBoxes.First(b => b.Id == a.BoxId);
                return new CashAdvanceDto(a.Id, a.BoxId, box.Name, a.Member, a.Purpose, Day(a.Date), a.Amount, ledger.Spent(a.Id), waiting.Where(p => p.AdvanceId == a.Id).Sum(p => p.Amount), a.SettledOn is { } on ? Day(on) : null, CanManage(box));
            }).ToList();
        var requestRows = (await requests.ListAsync(ct)).Where(r => r.Status == TopUpStatus.Open).Select(r => (Request: r, Box: seen.FirstOrDefault(b => b.Id == r.BoxId))).Where(r => r.Box is not null)
            .Select(r => new TopUpRequestDto(r.Request.Id, r.Box!.Id, r.Box.Name, r.Request.Amount, r.Request.Note, r.Request.By, r.Request.AskedOn, ledger.Balance(r.Box.Id), CanDecide(r.Request), Is(r.Request.By))).ToList();
        var owed = ledger.Owed().Where(o => holdsAny || Is(o.Member)).Select(o => new MemberOwedDto(o.Member, o.Amount)).ToList();
        return new(boxRows, advanceRows, requestRows, owed, member.IsOwner);
    }

    /// <summary>The boxes that are low, for the reminders, with who should hear about each.</summary>
    public async Task<IReadOnlyList<(string Text, string Holder)>> LowAsync(CancellationToken ct)
    {
        if (!await records.HasAsync(OrganizationPart.PettyCash, ct)) return [];
        var watched = (await boxes.ListAsync(ct)).Where(b => b is { IsClosed: false, LowAt: not null }).ToList();
        if (watched.Count == 0) return [];
        var ledger = await LedgerAsync(ct);
        return watched.Select(b => (Box: b, Balance: ledger.Balance(b.Id))).Where(b => b.Balance <= b.Box.LowAt)
            .Select(b => ($"{b.Box.Name} is low: Rs {b.Balance:N0} left.", b.Box.Holder)).ToList();
    }

    // ---- Boxes ----

    /// <summary>Opens a new box.</summary>
    public async Task<int> AddBoxAsync(SaveCashBoxRequest r, CancellationToken ct)
    {
        var box = new CashBox(r.Name, await HolderAsync(r.Holder, ct), r.FixedAmount, r.ApprovalLimit, r.LowAt);
        await RequireFreeNameAsync(box, ct);
        boxes.Add(box);
        await boxes.SaveAsync(ct);
        return box.Id;
    }

    /// <summary>Changes a box's name and amounts.</summary>
    public Task<bool> ChangeBoxAsync(int id, SaveCashBoxRequest r, CancellationToken ct) => WithBoxAsync(id, async box =>
    {
        box.Change(r.Name, r.FixedAmount, r.ApprovalLimit, r.LowAt);
        await RequireFreeNameAsync(box, ct);
    }, ct);

    /// <summary>Deletes a box nobody has used.</summary>
    public async Task<bool> RemoveBoxAsync(int id, CancellationToken ct)
    {
        if (await boxes.FindAsync(id, ct) is not { } box) return false;
        if (box.NextVoucher > 1 || (await movements.ListAsync(ct)).Any(m => m.BoxId == id) || (await counts.ListAsync(ct)).Any(c => c.BoxId == id) || (await requests.ListAsync(ct)).Any(r => r.BoxId == id)
            || (await bills.GetRecordsAsync(ct)).Concat(await bills.GetDeletedAsync(ct)).Any(b => b.Payments.Any(p => p.CashBoxId == id)))
            throw new DomainException("This box was already used, so it can only be closed.");
        boxes.Remove(box);
        await boxes.SaveAsync(ct);
        return true;
    }

    /// <summary>Closes an empty box that nothing is waiting for.</summary>
    public Task<bool> CloseBoxAsync(int id, CancellationToken ct) => WithBoxAsync(id, async box =>
    {
        if ((await advances.ListAsync(ct)).Any(a => a.BoxId == id && a.IsOpen)) throw new DomainException("Settle the open advances first.");
        if ((await bills.GetRecordsAsync(ct)).Any(b => b.Status == BillStatus.Waiting && b.Payments.Any(p => p.CashBoxId == id))) throw new DomainException("Some spending from this box is still waiting for approval.");
        foreach (var request in (await requests.ListAsync(ct)).Where(q => q.BoxId == id && q.Status == TopUpStatus.Open)) request.Decide(TopUpStatus.Cancelled, member.RequireName(), clock.GetUtcNow());
        box.Close((await LedgerAsync(ct)).Balance(id));
    }, ct);

    /// <summary>Opens a closed box again.</summary>
    public Task<bool> ReopenBoxAsync(int id, CancellationToken ct) => WithBoxAsync(id, box => { box.Reopen(); return Task.CompletedTask; }, ct);

    // ---- Money in and out ----

    /// <summary>Records opening cash, a top-up or money returned to the bank.</summary>
    public Task<bool> MoveMoneyAsync(int id, CashMoneyRequest r, CancellationToken ct) => ManageAsync(id, async box =>
    {
        RequireAmount(r.Amount);
        if (r.Kind is not (CashMovementKind.Opening or CashMovementKind.TopUp or CashMovementKind.ReturnedToBank)) throw new DomainException("Choose what the money is for.");
        if (r.Kind == CashMovementKind.Opening && HasOpening(await movements.ListAsync(ct), id)) throw new DomainException("This box already has its opening cash. Record a top-up instead.");
        var amount = r.Kind == CashMovementKind.ReturnedToBank ? -r.Amount : r.Amount;
        await TakeAsync(box, amount, ct);
        movements.Add(Entry(id, r.Kind, amount, ParseDay(r.Date), r.Note));
    }, ct);

    /// <summary>Moves cash to another box.</summary>
    public Task<bool> TransferAsync(int id, CashTransferRequest r, CancellationToken ct) => ManageAsync(id, async box =>
    {
        var (gone, arrived) = CashMovement.Transfer(id, r.ToBoxId, r.Amount, ParseDay(r.Date), member.RequireName(), clock.GetUtcNow(), r.Note);
        var to = await boxes.FindAsync(r.ToBoxId, ct) ?? throw new DomainException("Choose the other box.");
        to.Use();
        await TakeAsync(box, gone.Amount, ct);
        movements.Add(gone);
        movements.Add(arrived);
    }, ct);

    /// <summary>Undoes an entry with an opposite one; false when there is no such entry.</summary>
    public async Task<bool> ReverseAsync(int movementId, string? reason, CancellationToken ct)
    {
        if (await movements.FindAsync(movementId, ct) is not { } entry) return false;
        var box = entry.BoxId is { } boxId ? await RequireBoxAsync(boxId, ct) : null;
        if (box is null ? !member.IsOwner : !CanManage(box)) throw new DomainException(NotManager);
        var all = await movements.ListAsync(ct);
        if (!CanReverse(entry, all)) throw new DomainException(entry.Kind == CashMovementKind.AdvanceReturned ? "Open the advance again instead." : entry.Kind == CashMovementKind.CountDifference ? "Count the cash again instead." : "This entry was already undone.");

        if (box is not null) await TakeAsync(box, -entry.Amount, ct);
        movements.Add(entry.Reverse(today.Today, member.RequireName(), clock.GetUtcNow(), reason));
        if (entry is { Kind: CashMovementKind.AdvanceGiven, AdvanceId: { } advanceId })
        {
            if (await UsedAsync(advanceId, ct)) throw new DomainException("This advance has receipts. Settle it instead.");
            (await advances.FindAsync(advanceId, ct))!.Cancel(0);
        }

        if (entry.OtherBoxId is { } otherId)
        {
            var other = await RequireBoxAsync(otherId, ct);
            if (!CanManage(other)) throw new DomainException($"Only the owner, or whoever holds both {box!.Name} and {other.Name}, can undo this.");
            var pair = all.Single(m => m.BoxId == otherId && m.OtherBoxId == entry.BoxId && m.EnteredOn == entry.EnteredOn && m.Amount == -entry.Amount && m.ReversesId is null);
            await TakeAsync(other, -pair.Amount, ct);
            movements.Add(pair.Reverse(today.Today, member.RequireName(), clock.GetUtcNow(), reason));
        }

        await movements.SaveAsync(ct);
        return true;
    }

    /// <summary>Records a count; a difference goes into the box's records with its reason.</summary>
    public Task<bool> CountAsync(int id, CashCountRequest r, CancellationToken ct) => ManageAsync(id, async box =>
    {
        box.Use();
        var count = new CashCount(id, (await LedgerAsync(ct)).Balance(id), r.Counted, r.Reason, today.Today, member.RequireName(), clock.GetUtcNow());
        counts.Add(count);
        if (count.Difference != 0) movements.Add(Entry(id, CashMovementKind.CountDifference, count.Difference, count.Date, count.Reason));
        box.CountedForHandover(count);
    }, ct);

    /// <summary>Starts handing a box to another member.</summary>
    public Task<bool> StartHandoverAsync(int id, HandoverRequest r, CancellationToken ct) => WithBoxAsync(id, async box => box.StartHandover(await HolderAsync(r.To, ct)), ct);

    /// <summary>Stops a handover.</summary>
    public Task<bool> CancelHandoverAsync(int id, CancellationToken ct) => WithBoxAsync(id, box => { box.CancelHandover(); return Task.CompletedTask; }, ct);

    /// <summary>The new holder agrees with the count and takes the box over.</summary>
    public Task<bool> ConfirmHandoverAsync(int id, ConfirmHandoverRequest r, CancellationToken ct) => WithBoxAsync(id, async box =>
    {
        var count = box.HandoverCountId is { } countId ? await counts.FindAsync(countId, ct) : null;
        if (count is not null && count.Counted != r.Counted) throw new DomainException("The count changed since you opened it. Look at it again first.");
        box.ConfirmHandover(member.RequireName(), count, (await LedgerAsync(ct)).Balance(id));
    }, ct);

    // ---- Advances and money paid back ----

    /// <summary>Gives cash to a member to spend. Above the box's limit, only an approver or the owner can.</summary>
    public async Task<bool> GiveAdvanceAsync(int id, AdvanceRequest r, CancellationToken ct)
    {
        if (await boxes.FindAsync(id, ct) is not { } box) return false;
        if (!CanManage(box) && !member.CanApprove) throw new DomainException(NotManager);
        var to = await MemberAsync(r.Member, ct);
        if (r.Amount > box.ApprovalLimit && (!member.CanApprove || (!member.IsOwner && Is(to)))) throw new DomainException($"This is above the box's limit of Rs {box.ApprovalLimit:N0}. Ask the owner or an approver to record it.");
        var advance = new CashAdvance(id, to, r.Amount, ParseDay(r.Date), r.Purpose, member.RequireName());
        await TakeAsync(box, -advance.Amount, ct);
        advances.Add(advance);
        movements.Add(Entry(id, CashMovementKind.AdvanceGiven, -advance.Amount, advance.Date, advance.Purpose, to, advance));
        await advances.SaveAsync(ct);
        return true;
    }

    /// <summary>Closes an advance with the change handed in; false when there is no such advance.</summary>
    public Task<bool> SettleAdvanceAsync(int id, SettleAdvanceRequest r, CancellationToken ct) => WithAdvanceAsync(id, async (box, advance) =>
    {
        if ((await bills.GetRecordsAsync(ct)).Any(b => b.Status == BillStatus.Waiting && b.Payments.Any(p => p.AdvanceId == id))) throw new DomainException("Some of its receipts are still waiting for approval.");
        box.Use();
        advance.Settle((await LedgerAsync(ct)).Spent(id), Money.Round(r.Returned), today.Today);
        if (r.Returned > 0) movements.Add(Entry(box.Id, CashMovementKind.AdvanceReturned, r.Returned, today.Today, advance.Purpose, advance.Member, advance));
    }, ct);

    /// <summary>Opens a settled advance again and takes its change back out of the box; false when there is no such advance.</summary>
    public Task<bool> ReopenAdvanceAsync(int id, string? reason, CancellationToken ct) => WithAdvanceAsync(id, async (box, advance) =>
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("Enter the reason.");
        box.Use();
        advance.Reopen();
        var all = await movements.ListAsync(ct);
        if (all.LastOrDefault(m => m.AdvanceId == id && m.Kind == CashMovementKind.AdvanceReturned && m.ReversesId is null && !all.Any(x => x.ReversesId == m.Id)) is not { } change) return;
        await TakeAsync(box, -change.Amount, ct);
        movements.Add(change.Reverse(today.Today, member.RequireName(), clock.GetUtcNow(), reason));
    }, ct);

    /// <summary>Records money given back to a member, from a box or from the bank.</summary>
    public async Task PayBackAsync(PayBackRequest r, CancellationToken ct)
    {
        RequireAmount(r.Amount);
        var box = r.BoxId is { } id ? await RequireBoxAsync(id, ct) : null;
        if (box is null ? !member.IsOwner : !CanManage(box)) throw new DomainException(box is null ? "Only the owner can record money paid back from the bank." : NotManager);
        var ledger = await LedgerAsync(ct);
        var owed = ledger.Owed().FirstOrDefault(o => Same(o.Member, r.Member));
        if (owed is null || r.Amount > owed.Amount) throw new DomainException(owed is { Amount: > 0 } ? $"{owed.Member} gets back Rs {owed.Amount:N2} at most." : "Nothing is owed to this member.");
        if (box is not null) await TakeAsync(box, -r.Amount, ct);
        movements.Add(Entry(box?.Id, CashMovementKind.PaidBack, -r.Amount, ParseDay(r.Date), null, owed.Member));
        await movements.SaveAsync(ct);
    }

    // ---- Asking for a top-up ----

    /// <summary>Asks for more cash.</summary>
    public Task<bool> AskTopUpAsync(int id, AskTopUpRequest r, CancellationToken ct) => ManageAsync(id, async box =>
    {
        box.Use();
        if ((await requests.ListAsync(ct)).Any(q => q.BoxId == id && q.Status == TopUpStatus.Open)) throw new DomainException("There is already a request for this box.");
        requests.Add(new TopUpRequest(id, r.Amount, r.Note, member.RequireName(), clock.GetUtcNow()));
    }, ct);

    /// <summary>Accepts a request, which puts the money in the box; false when there is no such request.</summary>
    public async Task<bool> AcceptTopUpAsync(int id, CancellationToken ct)
    {
        if (await requests.FindAsync(id, ct) is not { } request) return false;
        RequireDecider(request);
        var box = await RequireBoxAsync(request.BoxId, ct);
        box.Use();
        request.Decide(TopUpStatus.Accepted, member.RequireName(), clock.GetUtcNow());
        movements.Add(Entry(box.Id, CashMovementKind.TopUp, request.Amount, today.Today, $"Asked for by {request.By}"));
        await requests.SaveAsync(ct);
        return true;
    }

    /// <summary>Refuses a request with a reason, or takes back one's own; false when there is no such request.</summary>
    public async Task<bool> RefuseTopUpAsync(int id, string? reason, bool cancel, CancellationToken ct)
    {
        if (await requests.FindAsync(id, ct) is not { } request) return false;
        if (cancel && !Is(request.By)) throw new DomainException("Only whoever asked can take the request back.");
        if (!cancel) RequireDecider(request);
        request.Decide(cancel ? TopUpStatus.Cancelled : TopUpStatus.Refused, member.RequireName(), clock.GetUtcNow(), reason);
        await requests.SaveAsync(ct);
        return true;
    }

    // ---- Reports ----

    /// <summary>A box's records for a period; null when there is no such box or the member may not see it.</summary>
    public async Task<CashReportDto?> ReportAsync(int id, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (await boxes.FindAsync(id, ct) is not { } box || !CanSee(box)) return null;
        var allBoxes = await boxes.ListAsync(ct);
        var entries = await movements.ListAsync(ct);
        var saved = await bills.GetRecordsAsync(ct);
        var lines = new CashLedger(entries, await advances.ListAsync(ct), saved).Lines(id, m => Describe(m, allBoxes));
        var before = lines.LastOrDefault(l => l.Date < from)?.Balance ?? 0;
        var shown = lines.Where(l => (from is null || l.Date >= from) && (to is null || l.Date <= to)).ToList();
        var numbers = saved.SelectMany(b => b.Payments.Where(p => p.CashBoxId == id && p.VoucherNo is not null).Select(p => (No: p.VoucherNo!.Value, Bill: b, p.AdvanceId))).ToLookup(v => v.No);
        var others = Enumerable.Range(1, box.NextVoucher - 1).Select(no => new OtherVoucherDto(no, numbers[no].FirstOrDefault() switch
        {
            { Bill: null } => "Cancelled",
            { Bill.Status: BillStatus.Waiting } => "Waiting for approval",
            { Bill.Status: BillStatus.Rejected } => "Rejected",
            { AdvanceId: not null } => "Paid from an advance",
            _ => "",
        })).Where(v => v.State.Length > 0).ToList();
        return new(box.Name, from is null ? null : Day(from.Value), to is null ? null : Day(to.Value), before,
            shown.Where(l => l.Amount > 0).Sum(l => l.Amount), -shown.Where(l => l.Amount < 0).Sum(l => l.Amount), shown.LastOrDefault()?.Balance ?? before,
            shown.Select(l => ToDto(l, entries, CanManage(box))).ToList(), others);
    }

    /// <summary>The same report as a spreadsheet file.</summary>
    public async Task<string?> ReportCsvAsync(int id, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        if (await ReportAsync(id, from, to, ct) is not { } report) return null;
        var csv = new StringBuilder("Date,What,Note,Entered by,Voucher,In,Out,Balance\r\n");
        Csv.Row(csv, ["", "Opening balance", "", "", "", "", "", Csv.Number(report.Opening)]);
        foreach (var l in report.Lines)
            Csv.Row(csv, [l.Date, l.Text, l.Note ?? "", l.By ?? "", l.Voucher?.ToString(CultureInfo.InvariantCulture) ?? "", l.Amount > 0 ? Csv.Number(l.Amount) : "", l.Amount < 0 ? Csv.Number(-l.Amount) : "", Csv.Number(l.Balance)]);
        return csv.ToString();
    }

    // ---- Shared ----

    private bool SeesAll => member.IsOwner || member.Role != MemberRole.Member;

    private bool CanManage(CashBox box) => member.IsOwner || box.IsHeldBy(member.Name);

    private bool CanSee(CashBox box) => SeesAll || CanManage(box) || Is(box.HandoverTo);

    private bool CanUse(CashAdvance advance, IEnumerable<CashBox> all) => Is(advance.Member) || all.Any(b => b.Id == advance.BoxId && CanManage(b));

    private bool CanDecide(TopUpRequest request) => member.IsOwner || (member.CanApprove && !Is(request.By));

    private void RequireDecider(TopUpRequest request)
    {
        if (!CanDecide(request)) throw new DomainException("Someone else has to decide on your own request.");
    }

    private bool Is(string? name) => Same(name, member.Name);

    private static bool Same(string? a, string? b) => a is not null && string.Equals(a, b?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool HasOpening(IReadOnlyList<CashMovement> entries, int boxId) => entries.Where(m => m.BoxId == boxId && m.Kind == CashMovementKind.Opening).Sum(m => m.Amount) != 0;

    private static bool CanReverse(CashMovement entry, IReadOnlyList<CashMovement> all) =>
        entry.ReversesId is null && entry.Kind is not (CashMovementKind.AdvanceReturned or CashMovementKind.CountDifference) && !all.Any(m => m.ReversesId == entry.Id);

    private async Task<CashLedger> LedgerAsync(CancellationToken ct) => new(await movements.ListAsync(ct), await advances.ListAsync(ct), await bills.GetAllAsync(ct));

    // Any bill naming the advance counts, also one waiting, rejected or in the bin.
    private async Task<bool> UsedAsync(int advanceId, CancellationToken ct) =>
        (await bills.GetRecordsAsync(ct)).Concat(await bills.GetDeletedAsync(ct)).Any(b => b.Payments.Any(p => p.AdvanceId == advanceId));

    private async Task TakeAsync(CashBox box, decimal change, CancellationToken ct)
    {
        box.Use();
        if (change < 0 && (await LedgerAsync(ct)).Balance(box.Id) + change < 0) throw new DomainException($"There is not enough cash in {box.Name} for this.");
    }

    private CashMovement Entry(int? boxId, CashMovementKind kind, decimal amount, DateOnly date, string? note, string? to = null, CashAdvance? advance = null) =>
        new(boxId, kind, amount, date, member.RequireName(), clock.GetUtcNow(), note, to, advance);

    private async Task<CashBox> RequireBoxAsync(int id, CancellationToken ct) => await boxes.FindAsync(id, ct) ?? throw new DomainException("That cash box does not exist.");

    private async Task<bool> WithBoxAsync(int id, Func<CashBox, Task> change, CancellationToken ct)
    {
        if (await boxes.FindAsync(id, ct) is not { } box) return false;
        await change(box);
        await boxes.SaveAsync(ct);
        return true;
    }

    private Task<bool> ManageAsync(int id, Func<CashBox, Task> change, CancellationToken ct) => WithBoxAsync(id, box => CanManage(box) ? change(box) : throw new DomainException(NotManager), ct);

    private async Task<bool> WithAdvanceAsync(int id, Func<CashBox, CashAdvance, Task> change, CancellationToken ct) =>
        await advances.FindAsync(id, ct) is { } advance && await ManageAsync(advance.BoxId, box => change(box, advance), ct);

    private async Task RequireFreeNameAsync(CashBox box, CancellationToken ct)
    {
        if ((await boxes.ListAsync(ct)).Any(b => b != box && Same(b.Name, box.Name))) throw new DomainException("Another box already has that name.");
    }

    private async Task<string> MemberAsync(string? name, CancellationToken ct) =>
        (await users.ListAsync(ct)).FirstOrDefault(u => Same(u.Name, name))?.Name ?? throw new DomainException("Choose a member.");

    private async Task<string> HolderAsync(string? name, CancellationToken ct)
    {
        var user = (await users.ListAsync(ct)).FirstOrDefault(u => Same(u.Name, name)) ?? throw new DomainException("Choose who looks after the box.");
        return user.AccessTo(AppArea.Expenses) == AccessLevel.Edit ? user.Name : throw new DomainException($"{user.Name} can't change expenses, so they can't look after a box.");
    }

    private DateOnly ParseDay(string? date)
    {
        if (string.IsNullOrWhiteSpace(date)) return today.Today;
        if (!DateOnly.TryParseExact(date.Trim(), "yyyy-MM-dd", out var day)) throw new DomainException("Enter the date as YYYY-MM-DD.");
        return day <= today.Today ? day : throw new DomainException("The date can't be in the future.");
    }

    private static void RequireAmount(decimal amount)
    {
        if (Money.Round(amount) <= 0) throw new DomainException("The amount must be above zero.");
    }

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd");

    private static CashLineDto ToDto(CashLine l, IReadOnlyList<CashMovement> entries, bool canManage) => new(Day(l.Date), l.Text, l.Movement?.Note ?? l.Bill?.Note, l.Movement?.By ?? l.Bill?.EnteredBy, l.Voucher, l.Amount, l.Balance,
        l.Bill?.Id, l.Movement?.Id, canManage && l.Movement is not null && CanReverse(l.Movement, entries));

    private static List<CashLineDto> SpendingSinceTopUp(CashLedger ledger, IReadOnlyList<CashMovement> entries, IReadOnlyList<CashBox> all, int boxId)
    {
        var last = entries.Where(m => m.BoxId == boxId && m.ReversesId is null && m.Kind is CashMovementKind.TopUp or CashMovementKind.Opening).Max(m => (DateTimeOffset?)m.EnteredOn);
        return ledger.Lines(boxId, m => Describe(m, all)).Where(l => l.Amount < 0 && (last is null || l.EnteredOn > last)).Select(l => ToDto(l, entries, false)).ToList();
    }

    private static string Describe(CashMovement m, IReadOnlyList<CashBox> all)
    {
        string Other() => all.FirstOrDefault(b => b.Id == m.OtherBoxId)?.Name ?? "another box";
        var text = m.Kind switch
        {
            CashMovementKind.Opening => "Opening cash",
            CashMovementKind.TopUp => "Top-up",
            CashMovementKind.ReturnedToBank => "Returned to the bank",
            CashMovementKind.TransferIn => $"From {Other()}",
            CashMovementKind.TransferOut => $"To {Other()}",
            CashMovementKind.AdvanceGiven => $"Advance to {m.Member}",
            CashMovementKind.AdvanceReturned => $"Change from {m.Member}'s advance",
            CashMovementKind.PaidBack => $"Paid back to {m.Member}",
            _ => m.Amount < 0 ? "Cash count: shortage" : "Cash count: extra",
        };
        return m.ReversesId is null ? text : $"Undone: {text}";
    }
}
