using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Household;
using Microsoft.AspNetCore.Identity;

namespace ExpenseTracker.Application.Services;

/// <summary>What members change about themselves.</summary>
public sealed class ProfileService(IStore<AppUser> users, IStore<MemberPhoto> photos, AuthService auth, IPasswordHasher<AppUser> hasher, TimeProvider clock)
{
    /// <summary>Changes the member's name, WhatsApp number and email; a new email needs the current password. False when missing.</summary>
    public async Task<bool> SaveAsync(int id, SaveProfileRequest r, CancellationToken ct)
    {
        if (await users.FindAsync(id, ct) is not { } user) return false;
        if (await auth.IsNameUsedAsync(AppUser.CleanName(r.Name), ct, except: id)) throw new DomainException("That name is already used.");
        var email = string.IsNullOrWhiteSpace(r.Email) ? null : Invite.CleanEmail(r.Email);
        if (email != user.Email)
        {
            // Whoever holds the address can reset the password.
            CheckPassword(user, r.CurrentPassword, "Enter your current password to change your email.");
            if (email is not null && await auth.IsEmailUsedAsync(email, id, ct)) throw new DomainException("Another member already uses that email.");
        }

        user.Rename(r.Name);
        user.ChangeEmail(email);
        await auth.SetNumberAsync(user, r.WhatsAppNumber, ct);
        await users.SaveAsync(ct);
        return true;
    }

    /// <summary>Changes the member's password once they give the current one. False when missing.</summary>
    public async Task<bool> ChangePasswordAsync(int id, ChangePasswordRequest r, CancellationToken ct)
    {
        if (await users.FindAsync(id, ct) is not { } user) return false;
        CheckPassword(user, r.Current, "The current password is not right.");
        AppUser.CheckPassword(r.New);
        user.ChangePassword(hasher.HashPassword(user, r.New!));
        await users.SaveAsync(ct);
        return true;
    }

    /// <summary>A member's photo; null when there is none.</summary>
    public async Task<MemberPhoto?> GetPhotoAsync(int id, CancellationToken ct) => await users.FindAsync(id, ct) is { PhotoChangedOn: not null } ? await photos.FindAsync(id, ct) : null;

    /// <summary>Changes the member's photo; null removes it. False when missing.</summary>
    public async Task<bool> SavePhotoAsync(int id, byte[]? data, CancellationToken ct)
    {
        if (await users.FindAsync(id, ct) is not { } user) return false;
        var photo = await photos.FindAsync(id, ct);
        if (data is null) { if (photo is not null) photos.Remove(photo); }
        else if (photo is null) photos.Add(new MemberPhoto(id, data));
        else photo.Change(data);
        user.PhotoChanged(data is null ? null : clock.GetUtcNow());
        await users.SaveAsync(ct);
        return true;
    }

    /// <summary>Takes the member out of the household at their own wish. False when missing.</summary>
    public async Task<bool> LeaveAsync(int id, string? password, CancellationToken ct)
    {
        if (await users.FindAsync(id, ct) is not { } user) return false;
        CheckPassword(user, password, "The password is not right.");
        return await auth.RemoveMemberAsync(id, ct);
    }

    private void CheckPassword(AppUser user, string? password, string message)
    {
        if (string.IsNullOrEmpty(password) || hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed) throw new DomainException(message);
    }
}
