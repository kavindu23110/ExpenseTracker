using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Cash;
using ExpenseTracker.Domain.Household;
using Microsoft.AspNetCore.Identity;

namespace ExpenseTracker.Application.Services;

/// <summary>Household members and their passwords.</summary>
public sealed class AuthService(IStore<AppUser> users, IStore<MemberPhoto> photos, IStore<PasswordReset> resets, IStore<CashBox> boxes, IStore<CashAdvance> advances, IPasswordHasher<AppUser> hasher, PlanLimits plan)
{
    /// <summary>True until the first account exists.</summary>
    public async Task<bool> NeedsSetupAsync(CancellationToken ct) => (await users.ListAsync(ct)).Count == 0;

    /// <summary>Creates the owner; only allowed while there are no accounts.</summary>
    public async Task<MemberDto> SetupAsync(CredentialsRequest r, CancellationToken ct)
    {
        if (!await NeedsSetupAsync(ct)) throw new DomainException("The first account already exists. Sign in instead.");
        return await CreateAsync(r, isOwner: true, ct);
    }

    /// <summary>Returns the member when the name and password match.</summary>
    public async Task<MemberDto?> SignInAsync(CredentialsRequest r, CancellationToken ct)
    {
        var user = await FindByNameAsync(r.Name, ct);
        if (user is null || string.IsNullOrEmpty(r.Password)) return null;
        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, r.Password);
        if (result == PasswordVerificationResult.Failed) return null;
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.ChangeHash(hasher.HashPassword(user, r.Password));
            await users.SaveAsync(ct);
        }

        return ToDto(user);
    }

    /// <summary>Finds a member by id.</summary>
    public async Task<MemberDto?> FindAsync(int id, CancellationToken ct) => await users.FindAsync(id, ct) is { } user ? ToDto(user) : null;

    /// <summary>Finds the member a session belongs to.</summary>
    public async Task<SessionMember?> FindSessionAsync(int id, CancellationToken ct) => await users.FindAsync(id, ct) is { } user ? new(ToDto(user), user.SessionVersion, user.Email) : null;

    /// <summary>Lists the household.</summary>
    public async Task<IReadOnlyList<MemberDto>> ListAsync(CancellationToken ct) =>
        (await users.ListAsync(ct)).OrderByDescending(u => u.IsOwner).ThenBy(u => u.Name).Select(ToDto).ToList();

    /// <summary>Adds a member.</summary>
    public Task<MemberDto> AddMemberAsync(CredentialsRequest r, CancellationToken ct) => CreateAsync(r, isOwner: false, ct);

    /// <summary>Adds someone who was invited, with the address the invitation went to.</summary>
    public async Task<MemberDto> AddInvitedAsync(CredentialsRequest r, string email, CancellationToken ct) =>
        await CreateAsync(r, isOwner: false, ct, await IsEmailUsedAsync(email, null, ct) ? null : email);

    /// <summary>True when a member already has the name.</summary>
    public async Task<bool> IsNameUsedAsync(string name, CancellationToken ct, int? except = null) => await FindByNameAsync(name, ct) is { } holder && holder.Id != except;

    /// <summary>True when another member already has the email.</summary>
    public async Task<bool> IsEmailUsedAsync(string email, int? except, CancellationToken ct) =>
        (await users.ListAsync(ct)).Any(u => u.Id != except && string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase));

    /// <summary>Adds someone who registered, with the password they chose.</summary>
    public async Task AddApprovedAsync(JoinRequest request, CancellationToken ct)
    {
        if (await IsNameUsedAsync(request.Name, ct)) throw new DomainException("That name is already used.");
        await RequireRoomAsync(ct);
        users.Add(new AppUser(request.Name, request.PasswordHash, isOwner: false));
        await users.SaveAsync(ct);
    }

    /// <summary>Removes a member, keeping their name on what they paid; the owner cannot be removed. False when missing.</summary>
    public async Task<bool> RemoveMemberAsync(int id, CancellationToken ct)
    {
        if (await users.FindAsync(id, ct) is not { } user) return false;
        if ((await boxes.ListAsync(ct)).FirstOrDefault(b => !b.IsClosed && b.IsHeldBy(user.Name)) is { } box) throw new DomainException($"{user.Name} looks after {box.Name}. Hand the box to someone else first.");
        if ((await advances.ListAsync(ct)).Any(a => a.IsOpen && string.Equals(a.Member, user.Name, StringComparison.OrdinalIgnoreCase))) throw new DomainException($"{user.Name} still has an advance to settle.");
        user.Remove();
        if (await photos.FindAsync(id, ct) is { } photo) photos.Remove(photo);
        foreach (var reset in (await resets.ListAsync(ct)).Where(r => r.UserId == id)) resets.Remove(reset);
        await users.SaveAsync(ct);
        return true;
    }

    /// <summary>Links a member's WhatsApp number, refusing one another member uses. False when missing.</summary>
    public async Task<bool> LinkWhatsAppAsync(int id, string? number, CancellationToken ct)
    {
        if (await users.FindAsync(id, ct) is not { } user) return false;
        await SetNumberAsync(user, number, ct);
        await users.SaveAsync(ct);
        return true;
    }

    /// <summary>Sets a member's number, refusing one another member uses; the caller saves.</summary>
    public async Task SetNumberAsync(AppUser user, string? number, CancellationToken ct)
    {
        user.LinkWhatsApp(number);
        if (user.WhatsAppNumber is not null && (await users.ListAsync(ct)).Any(u => u.Id != user.Id && u.WhatsAppNumber == user.WhatsAppNumber)) throw new DomainException("Another member already uses that number.");
    }

    /// <summary>Sets what a member may do in each area. False when missing.</summary>
    public async Task<bool> ChangeAccessAsync(int id, AccessDto access, CancellationToken ct)
    {
        if (await users.FindAsync(id, ct) is not { } user) return false;
        user.ChangeAccess(access.Expenses, access.Budgets, access.Shopping);
        await users.SaveAsync(ct);
        return true;
    }

    /// <summary>Sets which features are off for a member. False when missing.</summary>
    public async Task<bool> SetFeaturesAsync(int id, SetFeaturesRequest r, CancellationToken ct)
    {
        if (await users.FindAsync(id, ct) is not { } user) return false;
        user.TurnOff(FeatureNames.Parse(r.Off));
        await users.SaveAsync(ct);
        return true;
    }

    /// <summary>Makes a member an approver, an accountant or neither. False when missing.</summary>
    public async Task<bool> ChangeRoleAsync(int id, MemberRole role, CancellationToken ct)
    {
        if (await users.FindAsync(id, ct) is not { } user) return false;
        user.ChangeRole(role);
        await users.SaveAsync(ct);
        return true;
    }

    /// <summary>Saves a member's own colours. False when missing.</summary>
    public async Task<bool> ChangeThemeAsync(int id, ThemeDto theme, CancellationToken ct)
    {
        if (await users.FindAsync(id, ct) is not { } user) return false;
        user.ChangeTheme(theme.Main, theme.Highlight);
        await users.SaveAsync(ct);
        return true;
    }

    /// <summary>Refuses when the plan has no room for another member.</summary>
    public async Task RequireRoomAsync(CancellationToken ct) => await plan.RequireRoomAsync((await users.ListAsync(ct)).Count, ct);

    private async Task<MemberDto> CreateAsync(CredentialsRequest r, bool isOwner, CancellationToken ct, string? email = null)
    {
        AppUser.CheckPassword(r.Password);
        if (await FindByNameAsync(r.Name, ct) is not null) throw new DomainException("That name is already used.");
        if (!isOwner) await RequireRoomAsync(ct);
        var user = new AppUser(r.Name ?? "", "", isOwner);
        user.ChangeHash(hasher.HashPassword(user, r.Password!));
        user.ChangeEmail(email);
        users.Add(user);
        await users.SaveAsync(ct);
        return ToDto(user);
    }

    private async Task<AppUser?> FindByNameAsync(string? name, CancellationToken ct) =>
        (await users.ListAsync(ct)).FirstOrDefault(u => string.Equals(u.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static MemberDto ToDto(AppUser u) => new(u.Id, u.Name, u.IsOwner, u.WhatsAppNumber,
        new AccessDto(u.AccessTo(AppArea.Expenses), u.AccessTo(AppArea.Budgets), u.AccessTo(AppArea.Shopping)), new ThemeDto(u.MainColour, u.HighlightColour), FeatureNames.Of(u.IsOwner ? Feature.None : u.FeaturesOff),
        u.PhotoChangedOn is { } on ? $"/api/auth/members/{u.Id}/photo?v={on.ToUnixTimeMilliseconds()}" : null, u.Role);
}
