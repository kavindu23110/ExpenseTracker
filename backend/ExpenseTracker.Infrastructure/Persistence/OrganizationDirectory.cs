using System.Collections.Concurrent;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Household;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <inheritdoc />
public sealed class OrganizationDirectory(IDbContextFactory<DirectoryDbContext> contexts, OrganizationConnections connections, IConfiguration config, TimeProvider clock) : IOrganizationDirectory
{
    private readonly ConcurrentDictionary<int, bool> closed = new();
    private readonly SemaphoreSlim reserving = new(1);

    /// <summary>Keeps an organization shut until the app restarts, because its database could not be updated.</summary>
    public void Close(int id) => closed[id] = true;

    /// <inheritdoc />
    public async Task<OrganizationInfo?> FindAsync(int id, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        return Usable(await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id && o.IsReady, ct));
    }

    /// <inheritdoc />
    public async Task<OrganizationInfo?> FindAsync(string? name, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name)) return await FindAsync(Organization.FirstId, ct);
        var text = name.Trim();
        await using var db = await contexts.CreateDbContextAsync(ct);
        return Usable(await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Name == text && o.IsReady, ct));
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string? name, CancellationToken ct)
    {
        var text = name?.Trim() ?? "";
        await using var db = await contexts.CreateDbContextAsync(ct);
        return await db.Organizations.AnyAsync(o => o.Name == text, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<OrganizationInfo>> ListAsync(CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        return (await db.Organizations.AsNoTracking().Where(o => o.IsReady).OrderBy(o => o.Id).ToListAsync(ct)).Select(Usable).OfType<OrganizationInfo>().ToList();
    }

    /// <inheritdoc />
    public async Task<OrganizationInfo> ReserveAsync(string? name, CancellationToken ct)
    {
        await reserving.WaitAsync(ct);
        try
        {
            await using var db = await contexts.CreateDbContextAsync(ct);
            if (await db.Organizations.CountAsync(ct) >= config.GetValue("Organizations:Max", 25)) throw new DomainException("No more organizations can be registered here. Ask whoever runs this site.");
            var organization = new Organization(name, connections.NewDatabaseName(), clock.GetUtcNow());
            db.Organizations.Add(organization);
            await SaveNameAsync(db, ct);
            return ToInfo(organization);
        }
        finally
        {
            reserving.Release();
        }
    }

    /// <inheritdoc />
    public Task OpenAsync(int id, CancellationToken ct) => ChangeAsync(id, o => o.Open(), ct);

    /// <inheritdoc />
    public async Task ReleaseAsync(int id, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await db.Organizations.Where(o => o.Id == id && !o.IsReady).ExecuteDeleteAsync(ct);
    }

    /// <inheritdoc />
    public Task RenameAsync(int id, string name, CancellationToken ct) => ChangeAsync(id, o => o.Rename(name), ct);

    /// <inheritdoc />
    public async Task<bool> CountScanAsync(int id, DateOnly day, int limit, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        // One statement, so scans at the same moment are all counted.
        return await db.Organizations.Where(o => o.Id == id && (o.ScansOn == null || o.ScansOn != day || o.Scans < limit))
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Scans, o => o.ScansOn == day ? o.Scans + 1 : 1).SetProperty(o => o.ScansOn, day), ct) > 0;
    }

    private async Task ChangeAsync(int id, Action<Organization> change, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        change(await db.Organizations.SingleAsync(o => o.Id == id, ct));
        await SaveNameAsync(db, ct);
    }

    private static async Task SaveNameAsync(DirectoryDbContext db, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 }) { throw new DomainException("Another organization already uses that name."); }
    }

    private OrganizationInfo? Usable(Organization? o) => o is null || closed.ContainsKey(o.Id) ? null : ToInfo(o);

    private static OrganizationInfo ToInfo(Organization o) => new(o.Id, o.Name, o.DatabaseName);
}
