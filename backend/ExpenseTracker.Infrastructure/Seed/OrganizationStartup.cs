using ExpenseTracker.Application.Ports;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ExpenseTracker.Infrastructure.Seed;

/// <summary>Updates every organization's database when the app starts, behind its setting.</summary>
public sealed class OrganizationStartup(IDbContextFactory<DirectoryDbContext> contexts, OrganizationDirectory directory, OrganizationScopes scopes, IConfiguration config, TimeProvider clock, ILogger<OrganizationStartup> logger)
{
    /// <summary>Runs on startup.</summary>
    public async Task RunAsync(CancellationToken ct = default)
    {
        if (!config.GetValue<bool>("Database:ApplyMigrationsOnStartup")) return;
        var first = new OrganizationInfo(Organization.FirstId, Organization.FirstName, "");
        await PrepareAsync(first, ct);
        await using (var db = await contexts.CreateDbContextAsync(ct)) await db.Database.MigrateAsync(ct);
        await NameFirstAsync(first, ct);
        await ClearUnfinishedAsync(ct);

        // One that cannot be updated stays shut, and the others open.
        foreach (var organization in (await directory.ListAsync(ct)).Where(o => !o.IsFirst))
        {
            try
            {
                // Updating a missing database would make an empty one in its place.
                if (!await scopes.RunAsync(organization, s => s.GetRequiredService<AppDbContext>().Database.CanConnectAsync(ct))) throw new InvalidOperationException("The database cannot be reached.");
                await PrepareAsync(organization, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                directory.Close(organization.Id);
                logger.LogError(e, "The database of organization {Id} could not be updated, so it stays closed.", organization.Id);
            }
        }
    }

    /// <summary>Removes what is left of registrations that were cut off, freeing their names. Recent ones may still be running in another copy of the app.</summary>
    private async Task ClearUnfinishedAsync(CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        var before = clock.GetUtcNow().AddHours(-1);
        foreach (var left in await db.Organizations.AsNoTracking().Where(o => !o.IsReady && o.CreatedOn < before).ToListAsync(ct))
        {
            try
            {
                await scopes.RunAsync(new OrganizationInfo(left.Id, left.Name, left.DatabaseName), s => s.GetRequiredService<IOrganizationDatabase>().DeleteAsync(ct));
                await directory.ReleaseAsync(left.Id, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "What was made for organization {Id} could not be removed.", left.Id);
            }
        }
    }

    private Task PrepareAsync(OrganizationInfo organization, CancellationToken ct) => scopes.RunAsync(organization, s => s.GetRequiredService<IOrganizationDatabase>().PrepareAsync(ct));

    /// <summary>Takes over the name the first organization chose before there was a list.</summary>
    private async Task NameFirstAsync(OrganizationInfo first, CancellationToken ct)
    {
        if ((await directory.FindAsync(first.Id, ct))?.Name != Organization.FirstName) return;
        var name = (await scopes.RunAsync(first, s => s.GetRequiredService<BrandingService>().GetAsync(ct))).Name;
        if (name != Branding.DefaultName) await directory.RenameAsync(first.Id, name, ct);
    }
}
