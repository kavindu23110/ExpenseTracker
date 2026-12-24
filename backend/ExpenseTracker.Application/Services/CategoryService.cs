using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Categorisation;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Records;

namespace ExpenseTracker.Application.Services;

/// <summary>The categories table: built-in categories plus those the household added.</summary>
public sealed class CategoryService(IStore<SpendingCategory> categories, IBillRepository bills, IStore<Budget> budgets, IStore<RecurringBill> recurring, IStore<CustomChart> charts, IStore<Subscription> subscriptions, IStore<Account> accounts)
{
    /// <summary>Lists the household's own categories by name.</summary>
    public async Task<IReadOnlyList<string>> CustomAsync(CancellationToken ct) =>
        (await categories.ListAsync(ct)).Where(c => !c.BuiltIn).Select(c => c.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Lists every category, built-in ones first and Other last.</summary>
    public async Task<IReadOnlyList<string>> AllAsync(CancellationToken ct)
    {
        var all = await categories.ListAsync(ct);
        var builtIn = all.Where(c => c.BuiltIn).Select(c => c.Name).OrderBy(n => Order(n)).ToList();
        var custom = all.Where(c => !c.BuiltIn).Select(c => c.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase);
        return [.. builtIn.Where(n => n != BillCategory.Other), .. custom, .. builtIn.Where(n => n == BillCategory.Other)];
    }

    /// <summary>Rejects a category that does not exist.</summary>
    public async Task RequireAsync(string? category, CancellationToken ct)
    {
        if (category is null || !(await AllAsync(ct)).Contains(category)) throw new DomainException($"'{category}' is not a category.");
    }

    /// <summary>Adds a category, refusing a name already in use.</summary>
    public async Task AddAsync(string? name, CancellationToken ct)
    {
        var category = new SpendingCategory(name);
        if ((await AllAsync(ct)).Contains(category.Name, StringComparer.OrdinalIgnoreCase)) throw new DomainException($"{category.Name} is already a category.");
        categories.Add(category);
        await categories.SaveAsync(ct);
    }

    /// <summary>Removes a household category nothing uses; false when it does not exist.</summary>
    public async Task<bool> RemoveAsync(string name, CancellationToken ct)
    {
        if ((await categories.ListAsync(ct)).FirstOrDefault(c => !c.BuiltIn && c.Name == name) is not { } category) return false;
        var inUse = ((IEnumerable<Bill>)[.. await bills.GetRecordsAsync(ct), .. await bills.GetDeletedAsync(ct)]).Any(b => b.Category == category.Name || b.Items.Any(i => i.Category == category.Name))
            || (await budgets.ListAsync(ct)).Any(b => b.Category == category.Name)
            || (await recurring.ListAsync(ct)).Any(b => b.Category == category.Name || b.Changes.Any(c => c.Category == category.Name))
            || (await subscriptions.ListAsync(ct)).Any(s => s.Category == category.Name)
            || (await charts.ListAsync(ct)).Any(c => c.Category == category.Name);
        if (inUse) throw new DomainException($"{category.Name} is used by a bill, item, budget, recurring bill or chart, so it can't be removed.");
        foreach (var account in (await accounts.ListAsync(ct)).Where(a => a.Category == category.Name)) accounts.Remove(account);
        categories.Remove(category);
        await categories.SaveAsync(ct);
        return true;
    }

    private static int Order(string name) => BillCategory.All.ToList().IndexOf(name) is var i and >= 0 ? i : int.MaxValue;
}
