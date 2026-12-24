using System.Globalization;
using ExpenseTracker.Domain.Bills;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <summary>Works out what a save does to each bill, whichever part of the app makes the change.</summary>
internal static class BillHistory
{
    private const string BillId = "BillId";

    /// <summary>Adds a history line for every bill about to be added, changed or deleted, and notes who entered new ones.</summary>
    public static void Record(AppDbContext db, string? by, DateTimeOffset now)
    {
        var entries = db.ChangeTracker.Entries().ToList();
        var parts = entries.Where(e => e.Metadata.IsOwned() && e.Entity is BillItem or BillPayment && e.State is not (EntityState.Unchanged or EntityState.Detached))
            .Select(e => (int)e.Property(BillId).CurrentValue!).ToHashSet();
        foreach (var entry in entries.Where(e => e.Entity is Bill))
        {
            var bill = (Bill)entry.Entity;
            if (entry.State == EntityState.Added)
            {
                if (bill.EnteredOn is null) bill.Entered(by, now);
                db.BillChanges.Add(new BillChange(bill, by, now, "Entered", bill.Status == BillStatus.Waiting ? $"{Amount(bill.Amount)}, sent for approval" : Amount(bill.Amount)));
            }
            else if (entry.State == EntityState.Deleted)
                db.BillChanges.Add(new BillChange(null, by, now, "Deleted for good", $"{bill.Merchant}, {Day(bill.Date)}, {Amount(bill.Amount)}"));
            else if (entry.State == EntityState.Modified || parts.Contains(bill.Id))
            {
                if (Describe(db, entry, bill, entries) is var (action, details)) db.BillChanges.Add(new BillChange(bill, by, now, action, details));
            }
        }
    }

    private static (string Action, string? Details)? Describe(AppDbContext db, EntityEntry entry, Bill bill, List<EntityEntry> entries)
    {
        var lines = new List<string>();
        void Compare<T>(string property, string label, Func<T, string> show)
        {
            var p = entry.Property(property);
            var (before, after) = ((T)p.OriginalValue!, (T)p.CurrentValue!);
            if (!EqualityComparer<T>.Default.Equals(before, after)) lines.Add($"{label}: {show(before)} → {show(after)}");
        }

        Compare<string>(nameof(Bill.Merchant), "Shop", x => x);
        Compare<DateOnly>(nameof(Bill.Date), "Date", Day);
        Compare<decimal>(nameof(Bill.Amount), "Total", Amount);
        Compare<string>(nameof(Bill.Category), "Category", x => x);
        Compare<string?>(nameof(Bill.PaidBy), "Paid by", x => x ?? "not recorded");
        Compare<string?>(nameof(Bill.Recipient), "Paid to", x => x ?? "not recorded");
        Compare<string?>(nameof(Bill.Note), "Note", x => x ?? "none");
        Compare<string?>(nameof(Bill.BillNo), "Bill no.", x => x ?? "not recorded");
        Compare<DateOnly?>(nameof(Bill.DueOn), "Due", x => x is { } day ? Day(day) : "already paid");
        Compare<decimal?>(nameof(Bill.Tax), "Tax", x => x is { } tax ? Amount(tax) : "not recorded");
        Compare<int?>(nameof(Bill.ProjectId), "Project", x => x is { } id ? db.Projects.Find(id)?.Name ?? "removed" : "none");
        Compare<string?>(nameof(Bill.AccountCode), "Account code", x => x ?? "the category's");
        Compare<decimal?>(nameof(Bill.ForeignAmount), "Original amount", x => x?.ToString("N2", CultureInfo.InvariantCulture) ?? "none");
        Compare<decimal?>(nameof(Bill.Rate), "Exchange rate", x => x?.ToString("0.######", CultureInfo.InvariantCulture) ?? "none");
        CompareParts<BillPayment>(bill.DueOn is null ? "Paid from" : "Payments", p => $"{Where(p.From)}{(p.VoucherNo is { } no ? $" voucher {no}" : "")} {Amount(p.Amount)}");
        CompareParts<BillItem>("Items", i => $"{i.Name} {i.Qty.ToString("0.###", CultureInfo.InvariantCulture)} × {Amount(i.Price)}{(i.Category is null ? "" : $" ({i.Category})")}");

        // Rows are replaced as a whole, so only a real difference counts.
        void CompareParts<T>(string label, Func<T, string> show) where T : class
        {
            var own = entries.Where(e => e.Entity is T && (int)e.Property(BillId).CurrentValue! == bill.Id).ToList();
            string Text(IEnumerable<T> rows) => string.Join(", ", rows.Select(show));
            var before = Text(own.Where(e => e.State != EntityState.Added).Select(e => (T)e.OriginalValues.ToObject()));
            var after = Text(own.Where(e => e.State != EntityState.Deleted).Select(e => (T)e.Entity));
            if (before != after) lines.Add($"{label}: {(before.Length > 0 ? before : "not recorded")} → {(after.Length > 0 ? after : "not recorded")}");
        }

        var deleted = entry.Property(nameof(Bill.DeletedOn));
        var status = entry.Property(nameof(Bill.Status));
        var action = Equals(entry.Property(nameof(Bill.Refunded)).OriginalValue, bill.Refunded) ? "Changed" : entries.Any(e => e.Entity is BillPayment { Amount: < 0 } && e.State == EntityState.Added && (int)e.Property(BillId).CurrentValue! == bill.Id) || bill.DueOn is null ? "Refund" : "Credit note";
        if (action == "Changed" && lines.Count == 1 && lines[0].StartsWith("Payments: ", StringComparison.Ordinal)) action = "Payment changed";
        if (!Equals(deleted.OriginalValue, deleted.CurrentValue)) action = bill.DeletedOn is null ? "Restored" : "Deleted";
        else if (!Equals(status.OriginalValue, status.CurrentValue))
        {
            action = bill.Status switch
            {
                BillStatus.Waiting => "Sent for approval",
                BillStatus.Rejected => "Rejected",
                _ => bill.DecidedOn is null ? "No longer needs approval" : "Approved",
            };
            if (bill.RejectedReason is { } reason) lines.Add(reason);
        }

        return action == "Changed" && lines.Count == 0 ? null : (action, string.Join("\n", lines));
    }

    private static string Amount(decimal value) => $"Rs {value.ToString("N2", CultureInfo.InvariantCulture)}";

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd");

    private static string Where(PaidFrom from) => from switch { PaidFrom.PettyCash => "petty cash", PaidFrom.OwnMoney => "own money", _ => "bank or card" };
}
