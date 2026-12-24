using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain.Household;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ExpenseTracker.Application.Services;

/// <summary>Lets anyone start an organization of their own.</summary>
public sealed class OrganizationService(IOrganizationDirectory directory, OrganizationScopes scopes, ILogger<OrganizationService> logger)
{
    /// <summary>Creates an organization with its database and owner. Leaves nothing behind when a step fails.</summary>
    public async Task<(OrganizationInfo Organization, MemberDto Owner)> RegisterAsync(RegisterOrganizationRequest r, CancellationToken ct)
    {
        // Checked first, as making a database takes a while.
        AppUser.CheckPassword(r.Password);
        AppUser.CleanName(r.Name);
        var organization = await directory.ReserveAsync(r.Organization, ct);
        try
        {
            // Finished even if the visitor stops waiting, so nothing is left half made.
            var owner = await scopes.RunAsync(organization, async services =>
            {
                await services.GetRequiredService<IOrganizationDatabase>().PrepareAsync(CancellationToken.None);
                await services.GetRequiredService<BrandingService>().StartAsync(organization.Name, CancellationToken.None);
                return await services.GetRequiredService<AuthService>().SetupAsync(new CredentialsRequest(r.Name, r.Password), CancellationToken.None);
            });
            await directory.OpenAsync(organization.Id, CancellationToken.None);
            return (organization, owner);
        }
        catch
        {
            await DiscardAsync(organization);
            throw;
        }
    }

    private async Task DiscardAsync(OrganizationInfo organization)
    {
        try
        {
            await scopes.RunAsync(organization, services => services.GetRequiredService<IOrganizationDatabase>().DeleteAsync(CancellationToken.None));
            await directory.ReleaseAsync(organization.Id, CancellationToken.None);
        }
        catch (Exception e)
        {
            logger.LogError(e, "What was made for organization {Id} could not be removed.", organization.Id);
        }
    }
}
