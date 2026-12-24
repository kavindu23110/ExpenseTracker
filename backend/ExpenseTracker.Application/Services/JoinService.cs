using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Household;
using Microsoft.AspNetCore.Identity;

namespace ExpenseTracker.Application.Services;

/// <summary>How people join: registering and waiting for the owner, or following an emailed invitation.</summary>
public sealed class JoinService(IStore<JoinRequest> requests, IStore<Invite> invites, AuthService auth, IPasswordHasher<AppUser> hasher, EmailService email, BrandingService branding, TimeProvider clock)
{
    /// <summary>Records a request to join, for the owner to approve.</summary>
    public async Task RegisterAsync(CredentialsRequest r, CancellationToken ct)
    {
        if (await auth.NeedsSetupAsync(ct)) throw new DomainException("Create the owner account first.");
        AppUser.CheckPassword(r.Password);
        var name = AppUser.CleanName(r.Name);
        var waiting = await requests.ListAsync(ct);
        if (waiting.Any(w => SameName(w.Name, name)) || await auth.IsNameUsedAsync(name, ct)) throw new DomainException("That name is already used.");
        if (waiting.Count >= JoinRequest.MaxWaiting) throw new DomainException("Too many people are waiting to join. Ask the owner to look through them first.");
        requests.Add(new JoinRequest(name, hasher.HashPassword(new AppUser(name, "", false), r.Password!), clock.GetUtcNow()));
        await requests.SaveAsync(ct);
    }

    /// <summary>True when the name and password belong to someone still waiting.</summary>
    public async Task<bool> IsWaitingAsync(CredentialsRequest r, CancellationToken ct) =>
        !string.IsNullOrEmpty(r.Password)
        && (await requests.ListAsync(ct)).FirstOrDefault(w => SameName(w.Name, r.Name?.Trim())) is { } found
        && hasher.VerifyHashedPassword(new AppUser(found.Name, "", false), found.PasswordHash, r.Password) != PasswordVerificationResult.Failed;

    /// <summary>Lists who is waiting, longest first.</summary>
    public async Task<IReadOnlyList<JoinRequestDto>> ListRequestsAsync(CancellationToken ct) =>
        (await requests.ListAsync(ct)).OrderBy(w => w.RequestedOn).Select(w => new JoinRequestDto(w.Id, w.Name, w.RequestedOn)).ToList();

    /// <summary>Makes someone waiting a member. False when missing.</summary>
    public async Task<bool> ApproveAsync(int id, CancellationToken ct)
    {
        if (await requests.FindAsync(id, ct) is not { } request) return false;
        requests.Remove(request);
        await auth.AddApprovedAsync(request, ct);
        return true;
    }

    /// <summary>Turns someone away. False when missing.</summary>
    public async Task<bool> DeclineAsync(int id, CancellationToken ct)
    {
        if (await requests.FindAsync(id, ct) is not { } request) return false;
        requests.Remove(request);
        await requests.SaveAsync(ct);
        return true;
    }

    /// <summary>Emails an invitation, replacing any earlier one to the same address.</summary>
    public async Task InviteAsync(InviteRequest r, string from, CancellationToken ct)
    {
        if (!Uri.TryCreate(r.Site, UriKind.Absolute, out var site) || (site.Scheme != Uri.UriSchemeHttp && site.Scheme != Uri.UriSchemeHttps)) throw new DomainException("The site's address could not be read.");
        var token = Invite.NewToken();
        var invite = new Invite(r.Email, token, clock.GetUtcNow());
        // The token goes after the #, so browsers never send it to a server or proxy log.
        var link = $"{site.GetLeftPart(UriPartial.Authority)}/#join={token}";
        var app = (await branding.GetAsync(ct)).Name;
        await email.SendAsync(invite.Email, $"{from} invited you to {app}", $"""
            {from} invited you to {app}, to share their household's bills, budgets and shopping list.

            Create your account here:
            {link}

            The link works once, for {Invite.DaysOpen} days. If you were not expecting this, you can ignore it.
            """, ct);
        foreach (var earlier in (await invites.ListAsync(ct)).Where(i => string.Equals(i.Email, invite.Email, StringComparison.OrdinalIgnoreCase))) invites.Remove(earlier);
        invites.Add(invite);
        await invites.SaveAsync(ct);
    }

    /// <summary>Lists the invitations nobody has used yet.</summary>
    public async Task<IReadOnlyList<InviteDto>> ListInvitesAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return (await invites.ListAsync(ct)).OrderBy(i => i.ExpiresOn).Select(i => new InviteDto(i.Id, i.Email, i.ExpiresOn, i.ExpiresOn <= now)).ToList();
    }

    /// <summary>Cancels an invitation, so its link stops working. False when missing.</summary>
    public async Task<bool> CancelInviteAsync(int id, CancellationToken ct)
    {
        if (await invites.FindAsync(id, ct) is not { } invite) return false;
        invites.Remove(invite);
        await invites.SaveAsync(ct);
        return true;
    }

    /// <summary>Creates the invited person's account and uses up the invitation.</summary>
    public async Task<MemberDto> AcceptInviteAsync(AcceptInviteRequest r, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var invite = (await invites.ListAsync(ct)).FirstOrDefault(i => i.Accepts(r.Token, now))
            ?? throw new DomainException("This invitation has expired or was already used. Ask for a new one.");
        // Saved together with the new member.
        invites.Remove(invite);
        return await auth.AddMemberAsync(new CredentialsRequest(r.Name, r.Password), ct);
    }

    private static bool SameName(string a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
