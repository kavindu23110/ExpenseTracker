using System.Security.Claims;
using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Household;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace ExpenseTracker.Api;

/// <summary>Routes for signing in and signing up, managing household members, and how the app looks.</summary>
public static class AuthEndpoints
{
    public const string OwnerRole = "owner";
    public const string SignInLimit = "sign-in";
    public const string JoinLimit = "join";

    /// <summary>Maps the routes.</summary>
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapGet("/session", async (ClaimsPrincipal user, AuthService s, CancellationToken ct) =>
            new SessionDto(await s.NeedsSetupAsync(ct), CurrentId(user) is { } id ? await s.FindAsync(id, ct) : null));

        auth.MapPost("/setup", async (CredentialsRequest r, HttpContext http, AuthService s, CancellationToken ct) =>
        {
            var member = await s.SetupAsync(r, ct);
            await SignInAsync(http, member);
            return Results.Ok(member);
        }).RequireRateLimiting(SignInLimit);

        auth.MapPost("/login", async (CredentialsRequest r, HttpContext http, AuthService s, JoinService join, CancellationToken ct) =>
        {
            if (await s.SignInAsync(r, ct) is not { } member)
            {
                var detail = await join.IsWaitingAsync(r, ct) ? "The owner has not approved your account yet." : "That name or password is not right.";
                return Results.Problem(detail: detail, statusCode: StatusCodes.Status401Unauthorized);
            }

            await SignInAsync(http, member);
            return Results.Ok(member);
        }).RequireRateLimiting(SignInLimit);

        auth.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        auth.MapPost("/register", async (CredentialsRequest r, JoinService s, CancellationToken ct) => { await s.RegisterAsync(r, ct); return Results.NoContent(); }).RequireRateLimiting(JoinLimit);
        auth.MapPost("/invites/accept", async (AcceptInviteRequest r, HttpContext http, JoinService s, CancellationToken ct) =>
        {
            var member = await s.AcceptInviteAsync(r, ct);
            await SignInAsync(http, member);
            return Results.Ok(member);
        }).RequireRateLimiting(JoinLimit);

        var owner = new AuthorizeAttribute { Roles = OwnerRole };
        auth.MapGet("/members", (AuthService s, CancellationToken ct) => s.ListAsync(ct)).RequireAuthorization();
        auth.MapPost("/members", async (CredentialsRequest r, AuthService s, CancellationToken ct) => Results.Ok(await s.AddMemberAsync(r, ct))).RequireAuthorization(owner);
        auth.MapPut("/members/{id:int}/whatsapp", async (int id, LinkWhatsAppRequest r, AuthService s, CancellationToken ct) => await s.LinkWhatsAppAsync(id, r.Number, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);
        auth.MapDelete("/members/{id:int}", async (int id, AuthService s, CancellationToken ct) => await s.RemoveMemberAsync(id, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);

        auth.MapPut("/members/{id:int}/access", async (int id, AccessDto r, AuthService s, CancellationToken ct) => await s.ChangeAccessAsync(id, r, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);
        auth.MapPut("/theme", async (ThemeDto r, ClaimsPrincipal user, AuthService s, CancellationToken ct) =>
            CurrentId(user) is { } id && await s.ChangeThemeAsync(id, r, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization();

        auth.MapGet("/requests", (JoinService s, CancellationToken ct) => s.ListRequestsAsync(ct)).RequireAuthorization(owner);
        auth.MapPost("/requests/{id:int}/approve", async (int id, JoinService s, CancellationToken ct) => await s.ApproveAsync(id, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);
        auth.MapDelete("/requests/{id:int}", async (int id, JoinService s, CancellationToken ct) => await s.DeclineAsync(id, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);

        auth.MapGet("/invites", (JoinService s, CancellationToken ct) => s.ListInvitesAsync(ct)).RequireAuthorization(owner);
        auth.MapPost("/invites", async (InviteRequest r, ClaimsPrincipal user, JoinService s, CancellationToken ct) => { await s.InviteAsync(r, user.Identity?.Name ?? "Someone", ct); return Results.NoContent(); }).RequireAuthorization(owner);
        auth.MapDelete("/invites/{id:int}", async (int id, JoinService s, CancellationToken ct) => await s.CancelInviteAsync(id, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);

        // The sign-in page shows these, so they need no account.
        var branding = app.MapGroup("/api/branding");
        branding.MapGet("", (BrandingService s, CancellationToken ct) => s.GetAsync(ct));
        branding.MapGet("/logo", async (HttpContext http, BrandingService s, CancellationToken ct) =>
        {
            if (await s.GetLogoAsync(ct) is not var (data, type)) return Results.NotFound();
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers.CacheControl = "public, max-age=604800";
            return Results.File(data, type);
        });
        branding.MapPut("", async (SaveBrandingRequest r, BrandingService s, CancellationToken ct) => { await s.SaveAsync(r, ct); return Results.NoContent(); }).RequireAuthorization(owner);
        branding.MapPut("/logo", async (HttpRequest r, BrandingService s, CancellationToken ct) =>
        {
            // One byte over the limit is enough for the size check to refuse it.
            var data = new byte[Branding.MaxLogoBytes + 1];
            var length = await r.Body.ReadAtLeastAsync(data, data.Length, throwOnEndOfStream: false, ct);
            await s.SaveLogoAsync(data[..length], ct);
            return Results.NoContent();
        }).RequireAuthorization(owner);
        branding.MapDelete("/logo", async (BrandingService s, CancellationToken ct) => { await s.SaveLogoAsync(null, ct); return Results.NoContent(); }).RequireAuthorization(owner);

        var email = app.MapGroup("/api/settings/email").RequireAuthorization(owner);
        email.MapGet("", (EmailService s, CancellationToken ct) => s.GetSettingsAsync(ct));
        email.MapPut("", async (SaveEmailConfigRequest r, EmailService s, CancellationToken ct) => { await s.SaveAsync(r, ct); return Results.NoContent(); });
        email.MapDelete("", async (EmailService s, CancellationToken ct) => { await s.ClearAsync(ct); return Results.NoContent(); });
        email.MapPost("/test", async (EmailService s, CancellationToken ct) => { await s.SendTestAsync(ct); return Results.NoContent(); });
    }

    /// <summary>Reads the signed-in member's id.</summary>
    public static int? CurrentId(ClaimsPrincipal user) => int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private static Task SignInAsync(HttpContext http, MemberDto member)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, member.Id.ToString()), new(ClaimTypes.Name, member.Name)];
        if (member.IsOwner) claims.Add(new Claim(ClaimTypes.Role, OwnerRole));
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }
}
