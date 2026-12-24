using Anthropic;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Infrastructure.Email;
using ExpenseTracker.Infrastructure.Payments;
using ExpenseTracker.Infrastructure.Persistence;
using ExpenseTracker.Infrastructure.Reading;
using ExpenseTracker.Infrastructure.Seed;
using ExpenseTracker.Infrastructure.Superset;
using ExpenseTracker.Infrastructure.WhatsApp;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Infrastructure;

/// <summary>Registers persistence, seeding and the bill reader.</summary>
public static class DependencyInjection
{
    /// <summary>Adds the infrastructure layer.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config, bool isDevelopment)
    {
        var main = config.GetConnectionString("Default") ?? throw new InvalidOperationException("ConnectionStrings:Default is missing.");
        services.AddSingleton(new OrganizationConnections(main));
        services.AddScoped(sp => sp.GetRequiredService<OrganizationConnections>().NamesOf(sp.GetRequiredService<CurrentOrganization>().Info));
        services.AddDbContext<AppDbContext>((sp, o) => o
            .UseSqlServer(sp.GetRequiredService<OrganizationConnections>().For(sp.GetRequiredService<CurrentOrganization>().Info), Retry)
            .ReplaceService<IModelCacheKeyFactory, OrganizationModelCacheKeyFactory>());
        services.AddDbContextFactory<DirectoryDbContext>(o => o.UseSqlServer(main, sql => { Retry(sql); InDirectorySchema(sql); }));
        services.AddScoped<IPlanStore, PlanStore>();
        services.AddSingleton<ICardPayments, PayHerePayments>();
        services.Configure<PayHereOptions>(config.GetSection(PayHereOptions.Section));
        // The pretend card company exists only where the app is developed.
        services.PostConfigure<PayHereOptions>(o => o.Pretend &= isDevelopment);
        services.AddSingleton<OrganizationDirectory>();
        services.AddSingleton<IOrganizationDirectory>(sp => sp.GetRequiredService<OrganizationDirectory>());
        services.AddSingleton<OrganizationStartup>();
        // Containers restart with empty disks, so sign-in keys live in the database.
        services.AddDataProtection().SetApplicationName("ExpenseTracker").PersistKeysToDbContext<DirectoryDbContext>();
        services.AddScoped<IBillRepository, BillRepository>();
        services.AddScoped(typeof(IStore<>), typeof(EfStore<>));
        services.AddScoped<IItemMappingRepository, ItemMappingRepository>();
        services.AddScoped<IPriceWatchRepository, PriceWatchRepository>();
        services.AddScoped<IOrganizationDatabase, DatabaseInitialiser>();
        services.Configure<WhatsAppOptions>(config.GetSection(WhatsAppOptions.Section));
        services.AddSingleton<ISecretProtector, SecretProtector>();
        services.AddScoped<IWhatsAppClient, WhatsAppClient>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.Configure<SupersetOptions>(config.GetSection(SupersetOptions.Section));
        services.AddSingleton<ISupersetClient, SupersetClient>();
        services.Configure<ClaudeOptions>(config.GetSection(ClaudeOptions.Section));

        var claude = config.GetSection(ClaudeOptions.Section).Get<ClaudeOptions>() ?? new ClaudeOptions();
        var apiKey = claude.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey)) apiKey = config["ANTHROPIC_API_KEY"];
        // The CLI uses one person's own Claude plan, so only a developer's machine reads bills with it.
        var useCli = isDevelopment && claude.UseCli;
        var cliPath = useCli ? ClaudeCliBillReaderAdapter.FindCli(claude.CliPath) : null;
        var useApi = !useCli && !string.IsNullOrWhiteSpace(apiKey);
        services.AddSingleton<IBillReaderStatus>(new BillReaderStatus(useApi || cliPath is not null));
        if (cliPath is not null)
        {
            services.AddSingleton(sp => new ClaudeCliBillReaderAdapter(
                cliPath,
                sp.GetRequiredService<IOptions<ClaudeOptions>>(),
                sp.GetRequiredService<ILogger<ClaudeCliBillReaderAdapter>>()));
            AddLimitedReader<ClaudeCliBillReaderAdapter>(services);
        }
        else if (useApi)
        {
            services.AddSingleton(new AnthropicClient { ApiKey = apiKey! });
            services.AddSingleton<ClaudeBillReaderAdapter>();
            AddLimitedReader<ClaudeBillReaderAdapter>(services);
        }
        else
        {
            services.AddSingleton<IBillReader, UnconfiguredBillReader>();
        }

        return services;
    }

    /// <summary>Keeps the directory's migration history apart from the first organization's.</summary>
    public static void InDirectorySchema(SqlServerDbContextOptionsBuilder sql) => sql.MigrationsHistoryTable("__EFMigrationsHistory", DirectoryDbContext.Schema);

    private static void Retry(SqlServerDbContextOptionsBuilder sql) => sql.EnableRetryOnFailure(6, TimeSpan.FromSeconds(30), null);

    private static void AddLimitedReader<T>(IServiceCollection services) where T : IBillReader =>
        services.AddScoped<IBillReader>(sp => ActivatorUtilities.CreateInstance<LimitedBillReader>(sp, sp.GetRequiredService<T>()));
}
