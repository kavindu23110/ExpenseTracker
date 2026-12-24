using System.Security.Cryptography;
using System.Text;

namespace ExpenseTracker.Domain.Household;

/// <summary>The secret part of an emailed link; only its hash is stored.</summary>
public static class LinkToken
{
    /// <summary>Makes an unguessable token.</summary>
    public static string New() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    /// <summary>The stored form of a token.</summary>
    public static string HashOf(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>The secret as it goes in a link, naming the organization it belongs to.</summary>
    public static string InLink(int organizationId, string token) => $"{organizationId}.{token}";

    /// <summary>Splits what came from a link. Links from before there were organizations belong to the first.</summary>
    public static (int OrganizationId, string Token) FromLink(string? secret)
    {
        var at = secret?.IndexOf('.') ?? -1;
        if (at < 0) return (Organization.FirstId, secret ?? "");
        return (int.TryParse(secret.AsSpan(0, at), System.Globalization.NumberStyles.None, null, out var id) ? id : 0, secret![(at + 1)..]);
    }

    /// <summary>True when the token matches the stored hash and the link has not run out.</summary>
    public static bool Matches(string? token, string hash, DateTimeOffset expiresOn, DateTimeOffset now) => !string.IsNullOrEmpty(token) && now < expiresOn && HashOf(token) == hash;
}
