using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Application.Services;

/// <summary>The household's name, colours and logo.</summary>
public sealed class BrandingService(IStore<Branding> store)
{
    /// <summary>The branding in force; anyone may see it, as the sign-in page shows it.</summary>
    public async Task<BrandingDto> GetAsync(CancellationToken ct)
    {
        var b = await store.FindAsync(Branding.SingleId, ct) ?? new Branding();
        return new BrandingDto(b.Name, new ThemeDto(b.MainColour, b.HighlightColour), b.Logo is null ? null : $"/api/branding/logo?v={b.LogoVersion}");
    }

    /// <summary>The logo picture; null when there is none.</summary>
    public async Task<(byte[] Data, string Type)?> GetLogoAsync(CancellationToken ct) =>
        await store.FindAsync(Branding.SingleId, ct) is { Logo: { } logo, LogoType: { } type } ? (logo, type) : null;

    /// <summary>Changes the name and colours.</summary>
    public Task SaveAsync(SaveBrandingRequest r, CancellationToken ct) => ChangeAsync(b => b.Change(r.Name, r.Theme?.Main, r.Theme?.Highlight), ct);

    /// <summary>Changes the logo; null removes it.</summary>
    public Task SaveLogoAsync(byte[]? logo, CancellationToken ct) => ChangeAsync(b => b.ChangeLogo(logo), ct);

    private async Task ChangeAsync(Action<Branding> change, CancellationToken ct)
    {
        var branding = await store.FindAsync(Branding.SingleId, ct);
        if (branding is null) store.Add(branding = new Branding());
        change(branding);
        await store.SaveAsync(ct);
    }
}
