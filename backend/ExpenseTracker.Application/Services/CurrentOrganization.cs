using ExpenseTracker.Application.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.Application.Services;

/// <summary>The organization a request or background job works in. Set once; without one, the database cannot be reached.</summary>
public sealed class CurrentOrganization
{
    private OrganizationInfo? info;

    /// <summary>The organization; throws when none was chosen.</summary>
    public OrganizationInfo Info => info ?? throw new InvalidOperationException("No organization was chosen.");

    /// <summary>Chooses the organization.</summary>
    public void Use(OrganizationInfo organization)
    {
        if (info is not null && info.Id != organization.Id) throw new InvalidOperationException("Another organization is already in use here.");
        info = organization;
    }
}

/// <summary>Runs work inside a given organization, with services of its own.</summary>
public sealed class OrganizationScopes(IServiceScopeFactory scopes)
{
    /// <summary>Runs work and returns its result.</summary>
    public async Task<T> RunAsync<T>(OrganizationInfo organization, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CurrentOrganization>().Use(organization);
        return await work(scope.ServiceProvider);
    }

    /// <summary>Runs work.</summary>
    public Task RunAsync(OrganizationInfo organization, Func<IServiceProvider, Task> work) => RunAsync(organization, async services => { await work(services); return true; });
}
