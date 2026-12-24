using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Records;

namespace ExpenseTracker.Application.Services;

/// <summary>A shop with its bills added up, and the names merged into it.</summary>
public sealed record ShopDto(string Name, int BillCount, decimal Total, IReadOnlyList<string> Merged);

/// <summary>Shops to merge and which of their names to keep.</summary>
public sealed record MergeShopsRequest(IReadOnlyList<string>? Names, string? Into);

/// <summary>A merged name to make its own shop again.</summary>
public sealed record SeparateShopRequest(string? Name);

/// <summary>Suggested names that are different shops.</summary>
public sealed record DifferentShopsRequest(IReadOnlyList<string>? Names);

/// <summary>Merges shop names that mean the same shop, and separates them again.</summary>
public sealed class ShopService(IStore<ShopAlias> aliases, IStore<ShopDifference> differences, IStore<Bill> bills, IBillRepository billHistory, IStore<CustomChart> charts, IStore<Supplier> suppliers, IStore<Subscription> subscriptions)
{
    /// <summary>Every shop by name.</summary>
    public async Task<IReadOnlyList<ShopDto>> ListAsync(CancellationToken ct)
    {
        var known = await aliases.ListAsync(ct);
        var byShop = (await billHistory.GetRecordsAsync(ct)).ToLookup(b => b.Merchant);
        return byShop.Select(g => g.Key).Union(known.Select(a => a.Into))
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(n => new ShopDto(n, byShop[n].Count(), byShop[n].Sum(b => b.Amount), known.Where(a => a.Into == n).Select(a => a.Name).Order(StringComparer.OrdinalIgnoreCase).ToList()))
            .ToList();
    }

    /// <summary>Moves every chosen shop's bills and charts to the kept name, for future bills too.</summary>
    public async Task MergeAsync(MergeShopsRequest r, CancellationToken ct)
    {
        var names = (r.Names ?? []).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).Distinct().ToList();
        if (names.Count < 2) throw new DomainException("Choose at least two shops.");
        if (r.Into?.Trim() is not { } into || !names.Contains(into)) throw new DomainException("Choose which shop name to keep.");

        var all = await bills.ListAsync(ct);
        var known = await aliases.ListAsync(ct);
        if (names.FirstOrDefault(n => !all.Any(b => ShopAlias.Same(b.Merchant, n)) && !known.Any(a => ShopAlias.Same(a.Into, n))) is { } missing) throw new DomainException($"{missing} is not one of your shops.");

        foreach (var name in names.Where(n => n != into))
        {
            foreach (var earlier in known.Where(a => ShopAlias.Same(a.Into, name))) earlier.ChangeTo(into);
            if (known.FirstOrDefault(a => ShopAlias.Same(a.Name, name)) is { } existing) existing.ChangeTo(into);
            else
            {
                var alias = new ShopAlias(name, into);
                aliases.Add(alias);
                known.Add(alias);
            }
        }
        foreach (var self in known.Where(a => a.Name == a.Into)) aliases.Remove(self);

        foreach (var bill in all.Where(b => names.Any(n => ShopAlias.Same(n, b.Merchant)))) bill.MergeShop(into);
        foreach (var chart in (await charts.ListAsync(ct)).Where(c => names.Any(n => ShopAlias.Same(n, c.Shop)))) chart.FollowShop(into);
        foreach (var subscription in (await subscriptions.ListAsync(ct)).Where(s => names.Any(n => ShopAlias.Same(n, s.Supplier)))) subscription.FollowSupplier(into);
        var details = await suppliers.ListAsync(ct);
        var kept = details.FirstOrDefault(s => s.Shop == into);
        foreach (var supplier in details.Where(s => s.Shop != into && names.Any(n => ShopAlias.Same(n, s.Shop))))
        {
            if (kept is null) (kept = supplier).Follow(into);
            else
            {
                kept.FillFrom(supplier);
                suppliers.Remove(supplier);
            }
        }
        await aliases.SaveAsync(ct);
    }

    /// <summary>Remembers that the names are all different shops, so merging them is not suggested again.</summary>
    public async Task KeepApartAsync(DifferentShopsRequest r, CancellationToken ct)
    {
        var names = (r.Names ?? []).Where(n => !string.IsNullOrWhiteSpace(n)).DistinctBy(n => n.Trim().ToLowerInvariant()).ToList();
        if (names.Count < 2) throw new DomainException("Choose at least two shops.");
        if (names.Any(n => n.Trim().Length > 200)) throw new DomainException("The shop name is too long.");
        var known = await differences.ListAsync(ct);
        foreach (var (a, b) in names.SelectMany((a, i) => names.Skip(i + 1).Select(b => (a, b))))
            if (!known.Any(d => d.IsAbout(a, b))) differences.Add(new ShopDifference(a, b));
        await differences.SaveAsync(ct);
    }

    /// <summary>Gives a merged name its own bills back, and stops suggesting that merge; false when it is not merged. Charts stay on the kept shop.</summary>
    public async Task<bool> SeparateAsync(string? name, CancellationToken ct)
    {
        if ((await aliases.ListAsync(ct)).FirstOrDefault(a => ShopAlias.Same(a.Name, name)) is not { } alias) return false;
        foreach (var bill in (await bills.ListAsync(ct)).Where(b => ShopAlias.Same(b.OriginalMerchant, alias.Name))) bill.SeparateShop(alias.Name);
        aliases.Remove(alias);
        if (!ShopAlias.Same(alias.Name, alias.Into) && !(await differences.ListAsync(ct)).Any(d => d.IsAbout(alias.Name, alias.Into))) differences.Add(new ShopDifference(alias.Name, alias.Into));
        await aliases.SaveAsync(ct);
        return true;
    }
}
