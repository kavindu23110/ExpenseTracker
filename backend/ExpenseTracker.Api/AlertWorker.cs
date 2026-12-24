using ExpenseTracker.Application;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Application.Services;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Api;

/// <summary>Every half hour adds the bills of renewals and recurring bills that are due, and sends today's WhatsApp reminders when it is time.</summary>
public sealed class AlertWorker(IOrganizationDirectory directory, OrganizationScopes scopes, TimeProvider clock, IOptions<BillOptions> options, ILogger<AlertWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(30), clock);
        do
        {
            foreach (var organization in await ListAsync(stoppingToken))
            {
                try
                {
                    var hour = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone)).Hour;
                    if (organization.HasOrganizationRecords)
                    {
                        await scopes.RunAsync(organization, s => s.GetRequiredService<SubscriptionService>().RenewDueAsync(stoppingToken));
                        await scopes.RunAsync(organization, s => s.GetRequiredService<PlanningService>().AddUnpaidDueAsync(stoppingToken));
                    }

                    if (organization.HasOrganizationRecords) await scopes.RunAsync(organization, s => s.GetRequiredService<PlanService>().RemindAsync(organization, stoppingToken));
                    await scopes.RunAsync(organization, s => s.GetRequiredService<AlertService>().SendDailyAsync(hour, stoppingToken));
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    logger.LogError(e, "The daily work of organization {Id} could not be finished.", organization.Id);
                }
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task<IReadOnlyList<OrganizationInfo>> ListAsync(CancellationToken ct)
    {
        try
        {
            return await directory.ListAsync(ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "The organizations could not be listed for their reminders.");
            return [];
        }
    }
}
