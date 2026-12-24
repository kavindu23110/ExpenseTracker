using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ExpenseTracker.Infrastructure.Seed;

/// <summary>Applies migrations and seeds reference data, behind its setting.</summary>
public sealed class DatabaseInitialiser(AppDbContext db, IConfiguration config)
{
    /// <summary>Runs on startup.</summary>
    public async Task RunAsync(CancellationToken ct = default)
    {
        if (!config.GetValue<bool>("Database:ApplyMigrationsOnStartup")) return;
        await db.Database.MigrateAsync(ct);

        if (!await db.MarketPrices.AnyAsync(ct)) db.MarketPrices.AddRange(PriceWatchSeed.MarketPrices());
        if (!await db.InflationRates.AnyAsync(ct)) db.InflationRates.AddRange(PriceWatchSeed.Rates());

        await db.SaveChangesAsync(ct);
        await LinkBillItemsAsync(ct);
    }

    /// <summary>Links bill lines saved before items had their own table; saving a line links it.</summary>
    private async Task LinkBillItemsAsync(CancellationToken ct)
    {
        await db.Bills.AsSplitQuery().Where(b => b.Items.Any(i => EF.Property<int?>(i, AppDbContext.ItemId) == null)).LoadAsync(ct);
        foreach (var line in db.ChangeTracker.Entries<BillItem>().Where(e => e.Property(AppDbContext.ItemId).CurrentValue is null).ToList()) line.State = EntityState.Modified;
        await db.SaveChangesAsync(ct);
    }
}
