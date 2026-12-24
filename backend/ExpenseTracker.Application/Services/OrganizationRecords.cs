using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Organizations;

namespace ExpenseTracker.Application.Services;

/// <summary>Which organization-only parts can be used here, and the settings behind them. The household has none.</summary>
public sealed class OrganizationRecords(IStore<OrganizationSettings> store, CurrentOrganization organization, PlanLimits plan)
{
    /// <summary>The parts this version of the app has.</summary>
    public const OrganizationPart Built = OrganizationPart.PettyCash | OrganizationPart.SupplierBills | OrganizationPart.TaxAndSuppliers | OrganizationPart.Projects | OrganizationPart.NotesAndFiles
        | OrganizationPart.Subscriptions | OrganizationPart.AccountCodes | OrganizationPart.ForeignCurrency | OrganizationPart.BankMatching | OrganizationPart.MonthClosing;

    /// <summary>True in a registered organization, false in the household.</summary>
    public bool Available => organization.Info.HasOrganizationRecords;

    /// <summary>The parts that can be used now: turned on, and in the plan.</summary>
    public async Task<OrganizationPart> PartsAsync(CancellationToken ct) => await ShownAsync(ct) & await plan.PartsAsync(ct);

    /// <summary>The parts turned on. Those outside the plan can still be viewed and exported.</summary>
    public async Task<OrganizationPart> ShownAsync(CancellationToken ct) => Available ? (await SettingsAsync(ct)).PartsOn & Built : OrganizationPart.None;

    /// <summary>Why a part can't be used; null when it can. Viewing only needs it turned on.</summary>
    public async Task<string?> WhyNotAsync(OrganizationPart part, bool viewing, CancellationToken ct)
    {
        if (!(await ShownAsync(ct)).HasFlag(part)) return "This feature is turned off for your organization.";
        return viewing || await HasAsync(part, ct) ? null : await OutsidePlanAsync(part, ct);
    }

    /// <summary>True when a part can be used now.</summary>
    public async Task<bool> HasAsync(OrganizationPart part, CancellationToken ct) => (await PartsAsync(ct)).HasFlag(part);

    /// <summary>Refuses unless a part can be used now.</summary>
    public async Task RequireAsync(OrganizationPart part, string message, CancellationToken ct)
    {
        if (!await HasAsync(part, ct)) throw new DomainException(message);
    }

    /// <summary>The saved settings, or the ones everyone starts with.</summary>
    public async Task<OrganizationSettings> SettingsAsync(CancellationToken ct) => await store.FindAsync(OrganizationSettings.SingleId, ct) ?? new OrganizationSettings();

    /// <summary>The settings for the settings page.</summary>
    public async Task<OrganizationSettingsDto> GetAsync(CancellationToken ct)
    {
        var s = await SettingsAsync(ct);
        var inPlan = await plan.PartsAsync(ct);
        var plans = new Dictionary<string, string?>();
        foreach (var part in Enum.GetValues<OrganizationPart>().Where(p => p != OrganizationPart.None && !inPlan.HasFlag(p))) plans[OrganizationParts.Of(part)[0]] = await plan.PlanWithAsync(part, ct);
        return new(OrganizationParts.Of(s.PartsOn & Built), OrganizationParts.Of(Built), plans, s.ApprovalLimit, s.Address, s.Phone, s.RegistrationNumber, s.TaxNumber);
    }

    /// <summary>Turns parts on and off.</summary>
    public async Task SetPartsAsync(SetPartsRequest r, CancellationToken ct)
    {
        var parts = OrganizationParts.Parse(r.On);
        if ((parts & ~Built) != OrganizationPart.None) throw new DomainException("That feature is not available yet.");
        // One that is on already may stay on, to view what was entered.
        var added = parts & ~await ShownAsync(ct) & ~await plan.PartsAsync(ct);
        if (added != OrganizationPart.None) throw new DomainException(await OutsidePlanAsync(Enum.GetValues<OrganizationPart>().First(p => p != OrganizationPart.None && added.HasFlag(p)), ct));
        await ChangeAsync(s => s.TurnOn(parts), ct);
    }

    private async Task<string> OutsidePlanAsync(OrganizationPart part, CancellationToken ct) =>
        await plan.PlanWithAsync(part, ct) is { } name ? $"Your plan doesn't include this. It is included in {name}." : "No plan includes this now.";

    /// <summary>Saves the approval limit and the details printed on vouchers and reports.</summary>
    public Task SaveAsync(SaveOrganizationSettingsRequest r, CancellationToken ct) => ChangeAsync(s =>
    {
        s.ChangeApprovalLimit(r.ApprovalLimit);
        s.ChangeDetails(r.Address, r.Phone, r.RegistrationNumber, r.TaxNumber);
    }, ct);

    private async Task ChangeAsync(Action<OrganizationSettings> change, CancellationToken ct)
    {
        var saved = await store.FindAsync(OrganizationSettings.SingleId, ct);
        var settings = saved ?? new OrganizationSettings();
        change(settings);
        if (saved is null) store.Add(settings);
        await store.SaveAsync(ct);
    }
}
