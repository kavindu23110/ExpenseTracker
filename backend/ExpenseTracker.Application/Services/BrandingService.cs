using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Application.Services;

/// <summary>The organization's name, colours and logo.</summary>
public sealed class BrandingService(IStore<Branding> store, IOrganizationDirectory directory, CurrentOrganization organization)
{
    /// <summary>The app's own look, for people who are not signed in.</summary>
    public static BrandingDto Plain { get; } = new(Branding.DefaultName, new ThemeDto(null, null), null);

    /// <summary>The branding in force.</summary>
    public async Task<BrandingDto> GetAsync(CancellationToken ct)
    {
        var b = await store.FindAsync(Branding.SingleId, ct) ?? new Branding();
        return new BrandingDto(b.Name, new ThemeDto(b.MainColour, b.HighlightColour), b.Logo is null ? null : $"/api/branding/logo?v={organization.Info.Id}-{b.LogoVersion}");
    }

    /// <summary>The logo picture; null when there is none.</summary>
    public async Task<(byte[] Data, string Type)?> GetLogoAsync(CancellationToken ct) =>
        await store.FindAsync(Branding.SingleId, ct) is { Logo: { } logo, LogoType: { } type } ? (logo, type) : null;

    /// <summary>Changes the name and colours. The name is also what members type to sign in, so no two organizations share one.</summary>
    public Task SaveAsync(SaveBrandingRequest r, CancellationToken ct) => ChangeAsync(async b =>
    {
        b.Change(r.Name, r.Theme?.Main, r.Theme?.Highlight);
        // Only the first can go without a name, as a blank name means it when signing in.
        var name = string.IsNullOrWhiteSpace(r.Name) && organization.Info.IsFirst ? Organization.FirstName : Organization.CleanName(r.Name);
        await directory.RenameAsync(organization.Info.Id, name, ct);
    }, ct);

    /// <summary>Gives a new organization its name.</summary>
    public Task StartAsync(string name, CancellationToken ct) => ChangeAsync(b => { b.Change(name, null, null); return Task.CompletedTask; }, ct);

    /// <summary>Changes the logo; null removes it.</summary>
    public Task SaveLogoAsync(byte[]? logo, CancellationToken ct) => ChangeAsync(b => { b.ChangeLogo(logo); return Task.CompletedTask; }, ct);

    private async Task ChangeAsync(Func<Branding, Task> change, CancellationToken ct)
    {
        var branding = await store.FindAsync(Branding.SingleId, ct);
        if (branding is null) store.Add(branding = new Branding());
        await change(branding);
        await store.SaveAsync(ct);
    }
}
