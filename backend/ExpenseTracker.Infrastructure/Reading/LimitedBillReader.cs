using ExpenseTracker.Application.Ports;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.PriceWatch;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Infrastructure.Reading;

/// <summary>Limits how many bills an organization scans in a day, as one account pays for them all.</summary>
public sealed class LimitedBillReader(IBillReader reader, IOrganizationDirectory directory, CurrentOrganization organization, ITodayProvider today, PlanLimits plan, IOptions<ClaudeOptions> options) : IBillReader
{
    /// <inheritdoc />
    public async Task<BillReading> ReadAsync(byte[] data, string contentType, string? langHint, IReadOnlyList<MarketPrice> marketPrices, IReadOnlyList<string> categories, CancellationToken ct)
    {
        // The household has no plan.
        var limit = (await plan.PlanAsync(ct))?.DailyScans ?? options.Value.DailyScans;
        if (limit == 0) throw new DomainException("Your plan doesn't include scanning. Enter this bill by hand.");
        if (!await directory.CountScanAsync(organization.Info.Id, today.Today, limit, ct)) throw new DomainException($"{limit} bills were scanned today, which is the daily limit. Enter this one by hand, or scan it tomorrow.");
        return await reader.ReadAsync(data, contentType, langHint, marketPrices, categories, ct);
    }
}
