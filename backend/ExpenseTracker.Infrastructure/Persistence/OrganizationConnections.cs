using System.Collections.Concurrent;
using ExpenseTracker.Application.Ports;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <summary>Where each organization's database is, and the names read from it.</summary>
public sealed class OrganizationConnections(string main)
{
    private readonly ConcurrentDictionary<int, NameRegistries> names = new();

    /// <summary>The connection to an organization's own database.</summary>
    public string For(OrganizationInfo organization)
    {
        if (organization.IsFirst) return main;
        if (organization.DatabaseName.Length == 0) throw new InvalidOperationException($"Organization {organization.Id} has no database.");
        return new SqlConnectionStringBuilder(main) { InitialCatalog = organization.DatabaseName }.ConnectionString;
    }

    /// <summary>The names in an organization's database, shared by everything working in it.</summary>
    public NameRegistries NamesOf(OrganizationInfo organization) => names.GetOrAdd(organization.Id, _ => new NameRegistries(For(organization)));

    /// <summary>A name for a new database, starting with the main one's so they are listed together.</summary>
    public string NewDatabaseName() => $"{new SqlConnectionStringBuilder(main).InitialCatalog}_{Guid.NewGuid().ToString("N")[..12]}";
}

/// <summary>Gives each organization a model of its own, because the name converters in it belong to one database.</summary>
public sealed class OrganizationModelCacheKeyFactory : IModelCacheKeyFactory
{
    /// <inheritdoc />
    public object Create(DbContext context, bool designTime) => (context.GetType(), (context as AppDbContext)?.Names, designTime);
}
