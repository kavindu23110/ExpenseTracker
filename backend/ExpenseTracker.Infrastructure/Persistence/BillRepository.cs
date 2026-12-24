using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Categorisation;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <inheritdoc />
public sealed class BillRepository(AppDbContext db) : IBillRepository
{
    /// <inheritdoc />
    public Task<IReadOnlyList<Bill>> GetAllAsync(CancellationToken ct) => ListAsync(db.Bills.Where(b => b.DeletedOn == null && b.Status == BillStatus.Counted), ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<Bill>> GetRecordsAsync(CancellationToken ct) => ListAsync(db.Bills.Where(b => b.DeletedOn == null), ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<Bill>> GetDeletedAsync(CancellationToken ct) => ListAsync(db.Bills.Where(b => b.DeletedOn != null), ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<BillChange>> GetChangesAsync(int billId, CancellationToken ct) =>
        await db.BillChanges.AsNoTracking().Where(c => c.BillId == billId).OrderBy(c => c.Id).ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AttachmentInfo>> GetAttachmentsAsync(CancellationToken ct) =>
        await db.Attachments.AsNoTracking().OrderBy(a => a.Id).Select(a => new AttachmentInfo(a.Id, a.BillId, a.SubscriptionId, a.FileName, a.ContentType, a.By)).ToListAsync(ct);

    private static async Task<IReadOnlyList<Bill>> ListAsync(IQueryable<Bill> bills, CancellationToken ct) =>
        await bills.AsNoTracking().AsSplitQuery()
            .OrderByDescending(b => b.Date).ThenByDescending(b => b.Time).ThenByDescending(b => b.Id)
            .ToListAsync(ct);

    /// <inheritdoc />
    public Task<Bill?> FindAsync(int id, CancellationToken ct) =>
        db.Bills.AsNoTracking().AsSplitQuery().FirstOrDefaultAsync(b => b.Id == id && b.DeletedOn == null, ct);

    /// <inheritdoc />
    public Task<BillFile?> FindFileAsync(int billId, CancellationToken ct) =>
        db.BillFiles.AsNoTracking().FirstOrDefaultAsync(f => f.BillId == billId, ct);

    /// <inheritdoc />
    public async Task<string?> FindLearnedCategoryAsync(string merchant, CancellationToken ct) =>
        (await db.LearnedMerchants.AsNoTracking().ToListAsync(ct)).FirstOrDefault(m => ShopAlias.Same(m.Merchant, merchant))?.Category;

    /// <inheritdoc />
    public async Task AddAsync(Bill bill, string? categoryToRemember, CancellationToken ct)
    {
        db.Bills.Add(bill);
        if (categoryToRemember is not null) await RememberAsync(bill.Merchant, categoryToRemember, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <inheritdoc />
    public async Task<bool> UpdateAsync(int id, Action<Bill> change, CancellationToken ct)
    {
        var bill = await db.Bills.FirstOrDefaultAsync(b => b.Id == id && b.DeletedOn == null, ct);
        if (bill is null) return false;
        change(bill);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> RemoveAsync(int id, CancellationToken ct)
    {
        var bill = await db.Bills.Include(b => b.File).AsSplitQuery().FirstOrDefaultAsync(b => b.Id == id, ct);
        if (bill is null) return false;
        db.Bills.Remove(bill);
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> ChangeCategoryAsync(int id, string category, CancellationToken ct)
    {
        var bill = await db.Bills.FirstOrDefaultAsync(b => b.Id == id && b.DeletedOn == null, ct);
        if (bill is null) return false;
        bill.ChangeCategory(category);
        await RememberAsync(bill.Merchant, category, ct);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task RememberAsync(string merchant, string category, CancellationToken ct)
    {
        var learned = (await db.LearnedMerchants.ToListAsync(ct)).FirstOrDefault(m => ShopAlias.Same(m.Merchant, merchant));
        if (learned is null) db.LearnedMerchants.Add(new LearnedMerchant(merchant, category));
        else learned.ChangeTo(category);
    }
}
