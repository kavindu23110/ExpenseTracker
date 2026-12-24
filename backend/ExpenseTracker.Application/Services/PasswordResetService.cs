using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Household;
using Microsoft.AspNetCore.Identity;

namespace ExpenseTracker.Application.Services;

/// <summary>Someone asking for a link to choose a new password.</summary>
public sealed record ResetAsked(string? Organization, string Email);

/// <summary>Lets a member who forgot their password choose a new one through their email.</summary>
public sealed class PasswordResetService(IStore<AppUser> users, IStore<PasswordReset> resets, AuthService auth, EmailService email, IPasswordHasher<AppUser> hasher, TimeProvider clock)
{
    /// <summary>Emails a link when a member has the address. Run in the background, so the answer never shows whether one does.</summary>
    public async Task SendLinkAsync(ResetAsked asked, CancellationToken ct)
    {
        var address = asked.Email.Trim();
        if ((await users.ListAsync(ct)).FirstOrDefault(u => string.Equals(u.Email, address, StringComparison.OrdinalIgnoreCase)) is not { Email: { } to } user) return;
        var now = clock.GetUtcNow();
        var earlier = (await resets.ListAsync(ct)).Where(r => r.UserId == user.Id).ToList();
        if (earlier.Any(r => r.JustSent(now))) return;
        var token = LinkToken.New();
        foreach (var r in earlier) resets.Remove(r);
        resets.Add(new PasswordReset(user.Id, token, now));
        await resets.SaveAsync(ct);
        var link = await email.LinkAsync("reset", token, ct);
        await email.SendAsync(to, "Choose a new password", $"""
            Hello {user.Name},

            Choose a new password here:
            {link}

            The link works once, for an hour. If you did not ask for this, you can ignore it; your password has not changed.
            """, ct);
    }

    /// <summary>Sets a new password from a link, which signs the member out everywhere else.</summary>
    public async Task<MemberDto> ResetAsync(ResetPasswordRequest r, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var reset = (await resets.ListAsync(ct)).FirstOrDefault(x => x.Accepts(r.Token, now));
        if (reset is null || await users.FindAsync(reset.UserId, ct) is not { } user) throw new DomainException("This link has expired or was already used. Ask for a new one.");
        AppUser.CheckPassword(r.Password);
        user.ChangePassword(hasher.HashPassword(user, r.Password!));
        resets.Remove(reset);
        await users.SaveAsync(ct);
        return (await auth.FindAsync(user.Id, ct))!;
    }
}
