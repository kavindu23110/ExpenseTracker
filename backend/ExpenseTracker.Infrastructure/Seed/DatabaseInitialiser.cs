using ExpenseTracker.Application.Ports;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Infrastructure.Seed;

/// <inheritdoc />
public sealed class DatabaseInitialiser(AppDbContext db, CurrentOrganization organization) : IOrganizationDatabase
{
    /// <inheritdoc />
    public async Task PrepareAsync(CancellationToken ct)
    {
        try { await db.Database.MigrateAsync(ct); }
        catch (SqlException e) when (e.Number == 262) { throw new DomainException("This site is not allowed to create databases yet, so no organization can be registered. Tell whoever runs it."); }

        if (!await db.MarketPrices.AnyAsync(ct)) db.MarketPrices.AddRange(PriceWatchSeed.MarketPrices());
        if (!await db.InflationRates.AnyAsync(ct)) db.InflationRates.AddRange(PriceWatchSeed.Rates());

        await db.SaveChangesAsync(ct);
        await LinkBillItemsAsync(ct);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(CancellationToken ct)
    {
        if (organization.Info.IsFirst) throw new InvalidOperationException("The first organization's database is never deleted.");
        await db.Database.EnsureDeletedAsync(ct);
    }

    /// <summary>Links bill lines saved before items had their own table; saving a line links it.</summary>
    private async Task LinkBillItemsAsync(CancellationToken ct)
    {
        await db.Bills.AsSplitQuery().Where(b => b.Items.Any(i => EF.Property<int?>(i, AppDbContext.ItemId) == null)).LoadAsync(ct);
        foreach (var line in db.ChangeTracker.Entries<BillItem>().Where(e => e.Property(AppDbContext.ItemId).CurrentValue is null).ToList()) line.State = EntityState.Modified;
        await db.SaveChangesAsync(ct);
    }
}
