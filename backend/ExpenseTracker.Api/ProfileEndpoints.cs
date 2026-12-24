using System.Security.Claims;
using System.Threading.Channels;
using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Household;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace ExpenseTracker.Api;

/// <summary>Routes for what members change about themselves, and for a forgotten password.</summary>
public static class ProfileEndpoints
{
    /// <summary>Maps the routes.</summary>
    public static void MapProfileEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");
        auth.MapPost("/forgot", (ForgotPasswordRequest r, Channel<ResetAsked> queue) =>
        {
            if (!string.IsNullOrWhiteSpace(r.Email)) queue.Writer.TryWrite(new ResetAsked(r.Organization, r.Email));
            return Results.NoContent();
        }).RequireRateLimiting(AuthEndpoints.JoinLimit);
        auth.MapPost("/reset", async (ResetPasswordRequest r, HttpContext http, IOrganizationDirectory directory, OrganizationScopes scopes, CancellationToken ct) =>
        {
            var (organizationId, token) = LinkToken.FromLink(r.Token);
            var organization = await directory.FindAsync(organizationId, ct) ?? throw new DomainException("This link has expired or was already used. Ask for a new one.");
            return await scopes.RunAsync(organization, async services =>
            {
                var member = await services.GetRequiredService<PasswordResetService>().ResetAsync(r with { Token = token }, ct);
                await AuthEndpoints.SignInAsync(http, services, member.Id);
                return Results.NoContent();
            });
        }).RequireRateLimiting(AuthEndpoints.JoinLimit);

        var own = auth.MapGroup("").RequireAuthorization();
        own.MapGet("/members/{id:int}/photo", async (int id, HttpContext http, ProfileService s, CancellationToken ct) =>
        {
            if (await s.GetPhotoAsync(id, ct) is not { } photo) return Results.NotFound();
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers.CacheControl = "private, max-age=604800";
            return Results.File(photo.Data, photo.Type);
        });
        own.MapPut("/profile/photo", async (HttpRequest r, ClaimsPrincipal user, ProfileService s, CancellationToken ct) => Done(await s.SavePhotoAsync(Me(user), await ReadPictureAsync(r, ct), ct)));
        own.MapDelete("/profile/photo", async (ClaimsPrincipal user, ProfileService s, CancellationToken ct) => Done(await s.SavePhotoAsync(Me(user), null, ct)));
        own.MapPut("/theme", async (ThemeDto r, ClaimsPrincipal user, AuthService s, CancellationToken ct) => Done(await s.ChangeThemeAsync(Me(user), r, ct)));

        // These check the current password, so guesses are limited.
        own.MapPut("/profile", async (SaveProfileRequest r, ClaimsPrincipal user, ProfileService s, CancellationToken ct) => Done(await s.SaveAsync(Me(user), r, ct))).RequireRateLimiting(AuthEndpoints.PasswordLimit);
        own.MapPut("/password", async (ChangePasswordRequest r, HttpContext http, ProfileService s, CancellationToken ct) =>
        {
            if (!await s.ChangePasswordAsync(Me(http.User), r, ct)) return Results.NotFound();
            // The change ends every session, so this one starts again.
            await AuthEndpoints.SignInAsync(http, http.RequestServices, Me(http.User));
            return Results.NoContent();
        }).RequireRateLimiting(AuthEndpoints.PasswordLimit);
        own.MapPost("/leave", async (LeaveRequest r, HttpContext http, ProfileService s, CancellationToken ct) =>
        {
            if (!await s.LeaveAsync(Me(http.User), r.Password, ct)) return Results.NotFound();
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        }).RequireRateLimiting(AuthEndpoints.PasswordLimit);
    }

    /// <summary>Reads an uploaded picture; one byte over the limit is enough for the size check to refuse it.</summary>
    public static async Task<byte[]> ReadPictureAsync(HttpRequest request, CancellationToken ct)
    {
        var data = new byte[Picture.MaxBytes + 1];
        var length = await request.Body.ReadAtLeastAsync(data, data.Length, throwOnEndOfStream: false, ct);
        return data[..length];
    }

    private static int Me(ClaimsPrincipal user) => AuthEndpoints.CurrentId(user) ?? 0;

    private static IResult Done(bool found) => found ? Results.NoContent() : Results.NotFound();
}

/// <summary>Emails password links in the background, so asking takes the same time for any address.</summary>
public sealed class ResetWorker(Channel<ResetAsked> queue, IOrganizationDirectory directory, OrganizationScopes scopes, ILogger<ResetWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var asked in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                if (await directory.FindAsync(asked.Organization, stoppingToken) is { } organization)
                    await scopes.RunAsync(organization, s => s.GetRequiredService<PasswordResetService>().SendLinkAsync(asked, stoppingToken));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "A password link could not be sent.");
            }
        }
    }
}
