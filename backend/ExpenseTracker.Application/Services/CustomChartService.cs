using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Application.Services;

/// <summary>A chart design as sent to and from the page.</summary>
public sealed record CustomChartRequest(string Title, string Measure, string GroupBy, string Period, string ChartType, string? Category, string? Shop, int Top);

/// <summary>A saved chart with its numbers.</summary>
public sealed record CustomChartDto(int Id, string Title, string Measure, string GroupBy, string Period, string ChartType, string? Category, string? Shop, int Top, string CreatedBy, IReadOnlyList<ChartPoint> Points);

/// <summary>Charts household members design for the Statistics page.</summary>
public sealed class CustomChartService(IStore<CustomChart> charts, IBillRepository bills, CategoryService categories, ITodayProvider today)
{
    /// <summary>Every saved chart with current numbers, oldest first.</summary>
    public async Task<IReadOnlyList<CustomChartDto>> ListAsync(CancellationToken ct)
    {
        var all = await bills.GetAllAsync(ct);
        return (await charts.ListAsync(ct)).OrderBy(c => c.Id).Select(c => ToDto(c, CustomChartReport.Run(c, all, today.Today))).ToList();
    }

    /// <summary>Works out a design's numbers without saving it.</summary>
    public async Task<IReadOnlyList<ChartPoint>> PreviewAsync(CustomChartRequest r, CancellationToken ct)
    {
        var chart = await BuildAsync(r, "", ct);
        return CustomChartReport.Run(chart, await bills.GetAllAsync(ct), today.Today);
    }

    /// <summary>Saves a new chart.</summary>
    public async Task<int> AddAsync(CustomChartRequest r, string member, CancellationToken ct)
    {
        var chart = await BuildAsync(r, member, ct);
        charts.Add(chart);
        await charts.SaveAsync(ct);
        return chart.Id;
    }

    /// <summary>Changes a saved chart. False when missing.</summary>
    public async Task<bool> UpdateAsync(int id, CustomChartRequest r, CancellationToken ct)
    {
        if (await charts.FindAsync(id, ct) is not { } chart) return false;
        if (!string.IsNullOrWhiteSpace(r.Category)) await categories.RequireAsync(r.Category.Trim(), ct);
        chart.Change(r.Title, r.Measure, r.GroupBy, r.Period, r.ChartType, r.Category, r.Shop, r.Top);
        await charts.SaveAsync(ct);
        return true;
    }

    /// <summary>Deletes a saved chart. False when missing.</summary>
    public async Task<bool> RemoveAsync(int id, CancellationToken ct)
    {
        if (await charts.FindAsync(id, ct) is not { } chart) return false;
        charts.Remove(chart);
        await charts.SaveAsync(ct);
        return true;
    }

    private async Task<CustomChart> BuildAsync(CustomChartRequest r, string member, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(r.Category)) await categories.RequireAsync(r.Category.Trim(), ct);
        return new CustomChart(r.Title, r.Measure, r.GroupBy, r.Period, r.ChartType, r.Category, r.Shop, r.Top, member);
    }

    private static CustomChartDto ToDto(CustomChart c, IReadOnlyList<ChartPoint> points) =>
        new(c.Id, c.Title, c.Measure, c.GroupBy, c.Period, c.ChartType, c.Category, c.Shop, c.Top, c.CreatedBy, points);
}
