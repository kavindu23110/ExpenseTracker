using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;

namespace ExpenseTracker.Application.Services;

/// <summary>An organization's approvals, bin and bill history.</summary>
public sealed class BillReviewService(IBillRepository bills, IStore<Bill> store, PettyCashService cash, CurrentMember member, CurrentOrganization organization, ApprovalNotices notices, TimeProvider clock)
{
    /// <summary>The bills waiting for a decision, oldest first.</summary>
    public async Task<IReadOnlyList<WaitingBillDto>> WaitingAsync(CancellationToken ct) =>
        (await bills.GetRecordsAsync(ct)).Where(b => b.Status == BillStatus.Waiting).OrderBy(b => b.EnteredOn).ThenBy(b => b.Id)
            .Select(b => new WaitingBillDto(b.Id, b.Merchant, b.Category, b.Date.ToString("yyyy-MM-dd"), b.Amount, b.EnteredBy, b.EnteredOn, CanDecide(member, b))).ToList();

    /// <summary>True when a member may approve or reject a bill: nobody but the owner decides on their own.</summary>
    public static bool CanDecide(CurrentMember member, Bill bill) =>
        bill.Status == BillStatus.Waiting && member.CanApprove && (member.IsOwner || (!Same(bill.EnteredBy, member.Name) && !Same(bill.PaidBy, member.Name)));

    /// <summary>Approves a bill; false when there is no such bill.</summary>
    public Task<bool> ApproveAsync(int id, decimal amount, CancellationToken ct) => DecideAsync(id, async b =>
    {
        if (b.Amount != amount) throw new DomainException("This bill changed since you opened it. Look at it again before approving.");
        await cash.RequireOpenAdvanceAsync(b, ct);
        await cash.RequireCashAsync(b, ct);
        b.Approve(member.RequireName(), clock.GetUtcNow());
    }, ct);

    /// <summary>Rejects a bill; false when there is no such bill.</summary>
    public Task<bool> RejectAsync(int id, string? reason, CancellationToken ct) => DecideAsync(id, b => { b.Reject(member.RequireName(), clock.GetUtcNow(), reason); return Task.CompletedTask; }, ct);

    /// <summary>A bill's history, oldest first; null when there is no such bill.</summary>
    public async Task<IReadOnlyList<BillChangeDto>?> HistoryAsync(int id, CancellationToken ct) =>
        await bills.FindAsync(id, ct) is null ? null
            : (await bills.GetChangesAsync(id, ct)).Select(c => new BillChangeDto(c.By, c.On, c.Action, c.Details)).ToList();

    /// <summary>The bills in the bin, last deleted first.</summary>
    public async Task<IReadOnlyList<DeletedBillDto>> BinAsync(CancellationToken ct) =>
        (await bills.GetDeletedAsync(ct)).OrderByDescending(b => b.DeletedOn)
            .Select(b => new DeletedBillDto(b.Id, b.Merchant, b.Date.ToString("yyyy-MM-dd"), b.Amount, b.DeletedBy, b.DeletedOn!.Value)).ToList();

    /// <summary>Takes a bill out of the bin, unless the same bill was entered again; false when it is not there.</summary>
    public async Task<bool> RestoreAsync(int id, CancellationToken ct)
    {
        if (await store.FindAsync(id, ct) is not { DeletedOn: not null } bill) return false;
        if ((await bills.GetRecordsAsync(ct)).Any(bill.IsDuplicateOf)) throw new DomainException("The same bill was entered again, so this one can't be restored.");
        await cash.RequireOpenAdvanceAsync(bill, ct);
        if (bill.Status == BillStatus.Counted) await cash.RequireCashAsync(bill, ct);
        bill.Restore();
        await store.SaveAsync(ct);
        return true;
    }

    /// <summary>Deletes a bill in the bin for good; false when it is not there.</summary>
    public async Task<bool> EraseAsync(int id, CancellationToken ct)
    {
        if (await store.FindAsync(id, ct) is not { DeletedOn: not null }) return false;
        return await bills.RemoveAsync(id, ct);
    }

    private async Task<bool> DecideAsync(int id, Func<Bill, Task> decide, CancellationToken ct)
    {
        if (await store.FindAsync(id, ct) is not { DeletedOn: null } bill) return false;
        if (bill.Status == BillStatus.Waiting && !CanDecide(member, bill)) throw new DomainException("Someone else has to decide on your own bill.");
        await decide(bill);
        await store.SaveAsync(ct);
        notices.Decided(organization.Info, id);
        return true;
    }

    private static bool Same(string? a, string? b) => a is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
