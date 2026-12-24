using ExpenseTracker.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <summary>Lets "dotnet ef migrations add" run, which works in no organization and reads no database.</summary>
public sealed class DesignTimeAppDbContext : IDesignTimeDbContextFactory<AppDbContext>
{
    /// <inheritdoc />
    public AppDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer().Options, new NameRegistries(null), new CurrentOrganization(), new CurrentMember(), TimeProvider.System);
}

/// <inheritdoc cref="DesignTimeAppDbContext" />
public sealed class DesignTimeDirectoryDbContext : IDesignTimeDbContextFactory<DirectoryDbContext>
{
    /// <inheritdoc />
    public DirectoryDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<DirectoryDbContext>().UseSqlServer(DependencyInjection.InDirectorySchema).Options);
}
