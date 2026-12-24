using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Bills;
using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.Records;

namespace ExpenseTracker.Application.Services;

/// <summary>An organization's own lists: projects, supplier details and account codes.</summary>
public sealed class RecordListService(IStore<Project> projects, IStore<Supplier> suppliers, IStore<Account> accounts, IBillRepository bills, CategoryService categories, OrganizationRecords records, ITodayProvider today)
{
    /// <summary>Every project by name, hidden ones last.</summary>
    public async Task<IReadOnlyList<ProjectDto>> ProjectsAsync(CancellationToken ct)
    {
        var all = await bills.GetAllAsync(ct);
        return (await projects.ListAsync(ct)).OrderBy(p => p.IsHidden).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new ProjectDto(p.Id, p.Name, p.Budget, p.IsMonthly, p.IsHidden, p.Spent(all, today.Today), all.Where(b => b.ProjectId == p.Id).Sum(b => b.Amount))).ToList();
    }

    /// <summary>Adds a project.</summary>
    public async Task<int> AddProjectAsync(SaveProjectRequest r, CancellationToken ct)
    {
        var project = new Project(r.Name, r.Budget, r.IsMonthly);
        await RequireFreeNameAsync(project, ct);
        projects.Add(project);
        await projects.SaveAsync(ct);
        return project.Id;
    }

    /// <summary>Changes or hides a project; false when it does not exist.</summary>
    public async Task<bool> ChangeProjectAsync(int id, SaveProjectRequest r, CancellationToken ct)
    {
        if (await projects.FindAsync(id, ct) is not { } project) return false;
        project.Change(r.Name, r.Budget, r.IsMonthly, r.IsHidden);
        await RequireFreeNameAsync(project, ct);
        await projects.SaveAsync(ct);
        return true;
    }

    /// <summary>Deletes a project no bill uses; false when it does not exist.</summary>
    public async Task<bool> RemoveProjectAsync(int id, CancellationToken ct)
    {
        if (await projects.FindAsync(id, ct) is not { } project) return false;
        if ((await bills.GetRecordsAsync(ct)).Concat(await bills.GetDeletedAsync(ct)).Any(b => b.ProjectId == id)) throw new DomainException($"{project.Name} is used by bills, so it can only be hidden.");
        projects.Remove(project);
        await projects.SaveAsync(ct);
        return true;
    }

    /// <summary>Refuses a project that does not exist or was hidden.</summary>
    public async Task RequireProjectAsync(int id, CancellationToken ct)
    {
        if (await projects.FindAsync(id, ct) is not { IsHidden: false }) throw new DomainException("Choose a project from the list.");
    }

    /// <summary>Projects that used most of their budget, for the reminders.</summary>
    public async Task<IReadOnlyList<string>> BudgetsRunningOutAsync(CancellationToken ct)
    {
        if (!await records.HasAsync(OrganizationPart.Projects, ct)) return [];
        return (await ProjectsAsync(ct)).Where(p => !p.IsHidden && p.Budget is { } b && p.Spent * 100 >= b * AlertService.BudgetWarnPercent)
            .Select(p => p.Spent > p.Budget ? $"{p.Name} is over budget: Rs {p.Spent:N0} of Rs {p.Budget:N0}." : $"{p.Name} has used {p.Spent / p.Budget * 100:N0}% of its budget.").ToList();
    }

    /// <summary>Every shop with its supplier details.</summary>
    public async Task<IReadOnlyList<SupplierDto>> SuppliersAsync(CancellationToken ct)
    {
        var details = (await suppliers.ListAsync(ct)).ToDictionary(s => s.Shop);
        var byShop = (await bills.GetAllAsync(ct)).ToLookup(b => b.Merchant);
        return byShop.Select(g => g.Key).Union(details.Keys).Order(StringComparer.OrdinalIgnoreCase).Select(shop =>
        {
            var d = details.GetValueOrDefault(shop);
            return new SupplierDto(shop, byShop[shop].Count(), byShop[shop].Sum(b => b.Amount), byShop[shop].Sum(b => b.Unpaid), d?.TaxNumber, d?.Phone, d?.Email, d?.Address);
        }).ToList();
    }

    /// <summary>Saves a supplier's details.</summary>
    public async Task SaveSupplierAsync(SaveSupplierRequest r, CancellationToken ct)
    {
        var known = await suppliers.ListAsync(ct);
        if (r.Shop is null || (known.All(s => s.Shop != r.Shop) && (await bills.GetRecordsAsync(ct)).All(b => b.Merchant != r.Shop))) throw new DomainException("That supplier has no bills yet.");
        var supplier = known.FirstOrDefault(s => s.Shop == r.Shop);
        if (supplier is null) suppliers.Add(supplier = new Supplier(r.Shop));
        supplier.Change(r.TaxNumber, r.Phone, r.Email, r.Address);
        await suppliers.SaveAsync(ct);
    }

    /// <summary>Every category and other account with its code.</summary>
    public async Task<IReadOnlyList<AccountDto>> AccountsAsync(CancellationToken ct)
    {
        var known = await accounts.ListAsync(ct);
        return [.. (await categories.AllAsync(ct)).Select(c => new AccountDto(c, null, known.FirstOrDefault(a => a.Category == c)?.Code)),
            .. Enum.GetValues<AccountKind>().Select(k => new AccountDto(null, k, known.FirstOrDefault(a => a.Kind == k)?.Code))];
    }

    /// <summary>Saves the codes sent, and leaves the others alone.</summary>
    public async Task SaveAccountsAsync(SaveAccountsRequest r, CancellationToken ct)
    {
        var known = await accounts.ListAsync(ct);
        foreach (var a in r.Accounts ?? [])
        {
            if (a.Category is null == a.Kind is null) throw new DomainException("That account does not exist.");
            if (a.Category is not null) await categories.RequireAsync(a.Category, ct);
            else if (!Enum.IsDefined(a.Kind!.Value)) throw new DomainException("That account does not exist.");
            var saved = known.FirstOrDefault(x => x.Category == a.Category && x.Kind == a.Kind);
            if (string.IsNullOrWhiteSpace(a.Code)) { if (saved is not null) accounts.Remove(saved); }
            else if (saved is not null) saved.ChangeCode(a.Code);
            else accounts.Add(new Account(a.Category, a.Kind, a.Code));
        }
        await accounts.SaveAsync(ct);
    }

    private async Task RequireFreeNameAsync(Project project, CancellationToken ct)
    {
        if ((await projects.ListAsync(ct)).Any(p => p != project && string.Equals(p.Name, project.Name, StringComparison.OrdinalIgnoreCase))) throw new DomainException("Another project already has that name.");
    }
}
