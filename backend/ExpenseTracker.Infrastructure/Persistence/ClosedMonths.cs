using System.Globalization;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Cash;
using ExpenseTracker.Domain.Records;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <summary>Refuses a save that changes anything dated in a closed month, whichever part of the app makes it.</summary>
internal static class ClosedMonths
{
    // Merging and renaming shops changes no amount.
    private static readonly HashSet<string> Harmless = [nameof(Bill.Merchant), nameof(Bill.MerchantSi), nameof(Bill.OriginalMerchant), nameof(Bill.SubscriptionId)];

    /// <summary>Checks everything about to be saved.</summary>
    public static async Task CheckAsync(AppDbContext db, CancellationToken ct)
    {
        var changed = db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
        if (!changed.Any(e => e.Entity is Bill or BillItem or BillPayment or CashMovement or CashAdvance or Attachment)) return;
        var closed = (await db.MonthClosings.AsNoTracking().Where(c => c.ReopenedOn == null).Select(c => c.Month).ToListAsync(ct)).ToHashSet();
        if (closed.Count == 0) return;

        var dates = new List<DateOnly?>();
        foreach (var entry in changed)
        {
            switch (entry.Entity)
            {
                case Bill when entry.State != EntityState.Modified || entry.Properties.Any(p => p.IsModified && !Harmless.Contains(p.Metadata.Name)):
                    Add(entry, nameof(Bill.Date));
                    break;
                case BillItem:
                    if (db.ChangeTracker.Entries<Bill>().FirstOrDefault(b => b.Entity.Id == (int)entry.Property("BillId").CurrentValue!) is { } bill) Add(bill, nameof(Bill.Date));
                    break;
                // A bill of a closed month can still be paid later.
                case BillPayment:
                    Add(entry, nameof(BillPayment.Date));
                    break;
                case CashMovement:
                    Add(entry, nameof(CashMovement.Date));
                    break;
                case CashAdvance:
                    Add(entry, nameof(CashAdvance.SettledOn));
                    break;
                case Attachment { BillId: { } id }:
                    dates.Add(await db.Bills.Where(b => b.Id == id).Select(b => (DateOnly?)b.Date).FirstOrDefaultAsync(ct));
                    break;
            }
        }

        void Add(EntityEntry entry, string property)
        {
            var date = entry.Property(property);
            if (entry.State != EntityState.Added) dates.Add((DateOnly?)date.OriginalValue);
            if (entry.State != EntityState.Deleted) dates.Add((DateOnly?)date.CurrentValue);
        }

        if (dates.OfType<DateOnly>().Select(MonthClosing.FirstDay).Where(closed.Contains).Order().Cast<DateOnly?>().FirstOrDefault() is { } month)
            throw new DomainException($"{month.ToString("MMMM yyyy", CultureInfo.InvariantCulture)} is closed. The owner can open it again under Month closing.");
    }
}
