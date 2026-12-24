using System.Security.Claims;
using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;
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
    public const string PasswordLimit = "password";
    public const string OrganizationLimit = "organization";
    public const string NameCheckLimit = "name-check";
    private const string OrganizationClaim = "organization";
    private const string VersionClaim = "session-version";

    /// <summary>Maps the routes.</summary>
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");

        // Nobody is signed in on these routes, so each works in the organization the visitor names.
        auth.MapGet("/session", async (HttpContext http, IOrganizationDirectory directory, OrganizationScopes scopes, CancellationToken ct) =>
        {
            if (CurrentId(http.User) is { } id && await http.RequestServices.GetRequiredService<AuthService>().FindSessionAsync(id, ct) is { } session)
            {
                var records = http.RequestServices.GetRequiredService<OrganizationRecords>();
                var (parts, shown) = (await records.PartsAsync(ct), await records.ShownAsync(ct));
                return new SessionDto(false, session.Member, session.Email, http.RequestServices.GetRequiredService<CurrentOrganization>().Info.Name,
                    records.Available ? OrganizationParts.Of(parts) : null, records.Available ? OrganizationParts.Of(shown & ~parts) : null);
            }

            return new SessionDto(await scopes.RunAsync(await FirstAsync(directory, ct), s => s.GetRequiredService<AuthService>().NeedsSetupAsync(ct)), null);
        });

        auth.MapPost("/setup", async (CredentialsRequest r, HttpContext http, IOrganizationDirectory directory, OrganizationScopes scopes, CancellationToken ct) =>
            await scopes.RunAsync(await FirstAsync(directory, ct), async s => await EnterAsync(http, s, await s.GetRequiredService<AuthService>().SetupAsync(r, ct)))).RequireRateLimiting(SignInLimit);

        auth.MapPost("/login", async (SignInRequest r, HttpContext http, IOrganizationDirectory directory, OrganizationScopes scopes, CancellationToken ct) =>
        {
            // A wrong organization reads the same as a wrong password.
            var refused = Results.Problem(detail: "That organization, name or password is not right.", statusCode: StatusCodes.Status401Unauthorized);
            if (await directory.FindAsync(r.Organization, ct) is not { } organization) return refused;
            return await scopes.RunAsync(organization, async s =>
            {
                if (await s.GetRequiredService<AuthService>().SignInAsync(r.Credentials, ct) is { } member) return await EnterAsync(http, s, member);
                return await s.GetRequiredService<JoinService>().IsWaitingAsync(r.Credentials, ct)
                    ? Results.Problem(detail: "The owner has not approved your account yet.", statusCode: StatusCodes.Status401Unauthorized)
                    : refused;
            });
        }).RequireRateLimiting(SignInLimit);

        auth.MapPost("/register", async (SignInRequest r, IOrganizationDirectory directory, OrganizationScopes scopes, CancellationToken ct) =>
        {
            var organization = await directory.FindAsync(r.Organization, ct) ?? throw new DomainException("There is no organization with that name. Check it with the person who told you about it.");
            await scopes.RunAsync(organization, s => s.GetRequiredService<JoinService>().RegisterAsync(r.Credentials, ct));
            return Results.NoContent();
        }).RequireRateLimiting(JoinLimit);

        auth.MapPost("/invites/accept", async (AcceptInviteRequest r, HttpContext http, IOrganizationDirectory directory, OrganizationScopes scopes, CancellationToken ct) =>
        {
            var (organizationId, token) = LinkToken.FromLink(r.Token);
            var organization = await directory.FindAsync(organizationId, ct) ?? throw new DomainException("This invitation has expired or was already used. Ask for a new one.");
            return await scopes.RunAsync(organization, async s => await EnterAsync(http, s, await s.GetRequiredService<JoinService>().AcceptInviteAsync(r with { Token = token }, ct)));
        }).RequireRateLimiting(JoinLimit);

        // Only for the hint while typing; registering checks again.
        app.MapGet("/api/organizations/exists", async (string? name, IOrganizationDirectory directory, CancellationToken ct) => new { exists = await directory.ExistsAsync(name, ct) }).RequireRateLimiting(NameCheckLimit);
        app.MapPost("/api/organizations", async (RegisterOrganizationRequest r, HttpContext http, OrganizationService organizations, OrganizationScopes scopes, CancellationToken ct) =>
        {
            var (organization, owner) = await organizations.RegisterAsync(r, ct);
            return await scopes.RunAsync(organization, s => EnterAsync(http, s, owner));
        }).RequireRateLimiting(OrganizationLimit);

        auth.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        var owner = new AuthorizeAttribute { Roles = OwnerRole };
        auth.MapGet("/members", (AuthService s, CancellationToken ct) => s.ListAsync(ct)).RequireAuthorization();
        auth.MapPost("/members", async (CredentialsRequest r, AuthService s, CancellationToken ct) => Results.Ok(await s.AddMemberAsync(r, ct))).RequireAuthorization(owner);
        auth.MapPut("/members/{id:int}/whatsapp", async (int id, LinkWhatsAppRequest r, AuthService s, CancellationToken ct) => await s.LinkWhatsAppAsync(id, r.Number, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);
        auth.MapDelete("/members/{id:int}", async (int id, AuthService s, CancellationToken ct) => await s.RemoveMemberAsync(id, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);

        auth.MapPut("/members/{id:int}/access", async (int id, AccessDto r, AuthService s, CancellationToken ct) => await s.ChangeAccessAsync(id, r, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);
        auth.MapPut("/members/{id:int}/features", async (int id, SetFeaturesRequest r, AuthService s, CancellationToken ct) => await s.SetFeaturesAsync(id, r, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);

        auth.MapGet("/requests", (JoinService s, CancellationToken ct) => s.ListRequestsAsync(ct)).RequireAuthorization(owner);
        auth.MapPost("/requests/{id:int}/approve", async (int id, JoinService s, CancellationToken ct) => await s.ApproveAsync(id, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);
        auth.MapDelete("/requests/{id:int}", async (int id, JoinService s, CancellationToken ct) => await s.DeclineAsync(id, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);

        auth.MapGet("/invites", (JoinService s, CancellationToken ct) => s.ListInvitesAsync(ct)).RequireAuthorization(owner);
        auth.MapPost("/invites", async (InviteRequest r, ClaimsPrincipal user, JoinService s, CancellationToken ct) => { await s.InviteAsync(r, user.Identity?.Name ?? "Someone", ct); return Results.NoContent(); }).RequireAuthorization(owner);
        auth.MapDelete("/invites/{id:int}", async (int id, JoinService s, CancellationToken ct) => await s.CancelInviteAsync(id, ct) ? Results.NoContent() : Results.NotFound()).RequireAuthorization(owner);

        var branding = app.MapGroup("/api/branding");
        // The sign-in page asks too, and gets the app's own look.
        branding.MapGet("", async (HttpContext http, CancellationToken ct) => CurrentId(http.User) is null ? BrandingService.Plain : await http.RequestServices.GetRequiredService<BrandingService>().GetAsync(ct));
        branding.MapGet("/logo", async (HttpContext http, BrandingService s, CancellationToken ct) =>
        {
            if (await s.GetLogoAsync(ct) is not var (data, type)) return Results.NotFound();
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers.CacheControl = "private, max-age=604800";
            return Results.File(data, type);
        }).RequireAuthorization();
        branding.MapPut("", async (SaveBrandingRequest r, BrandingService s, CancellationToken ct) => { await s.SaveAsync(r, ct); return Results.NoContent(); }).RequireAuthorization(owner);
        branding.MapPut("/logo", async (HttpRequest r, BrandingService s, CancellationToken ct) =>
        {
            await s.SaveLogoAsync(await ProfileEndpoints.ReadPictureAsync(r, ct), ct);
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

    /// <summary>Chooses the session's organization, ends a session whose member left or changed their password, and keeps the name in it up to date.</summary>
    public static async Task CheckSessionAsync(CookieValidatePrincipalContext c)
    {
        var services = c.HttpContext.RequestServices;
        var organization = await OrganizationOfAsync(c.Principal, services.GetRequiredService<IOrganizationDirectory>(), c.HttpContext.RequestAborted);
        SessionMember? session = null;
        if (organization is not null && CurrentId(c.Principal!) is { } id)
        {
            services.GetRequiredService<CurrentOrganization>().Use(organization);
            session = await services.GetRequiredService<AuthService>().FindSessionAsync(id, c.HttpContext.RequestAborted);
        }

        // Cookies from before versions existed count as version 0.
        if (session is null || (c.Principal!.FindFirstValue(VersionClaim) ?? "0") != session.Version.ToString())
        {
            c.RejectPrincipal();
            return;
        }

        services.GetRequiredService<CurrentMember>().Use(session.Member.Id, session.Member.Name, session.Member.IsOwner, session.Member.Role);

        if (c.Principal!.Identity?.Name == session.Member.Name) return;
        c.ReplacePrincipal(PrincipalOf(session, organization!));
        c.ShouldRenew = true;
    }

    /// <summary>Starts a session for a member, in the organization the services work in.</summary>
    public static async Task SignInAsync(HttpContext http, IServiceProvider services, int memberId)
    {
        if (await services.GetRequiredService<AuthService>().FindSessionAsync(memberId, http.RequestAborted) is { } session)
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, PrincipalOf(session, services.GetRequiredService<CurrentOrganization>().Info));
    }

    private static async Task<IResult> EnterAsync(HttpContext http, IServiceProvider services, MemberDto member)
    {
        await SignInAsync(http, services, member.Id);
        return Results.Ok(member);
    }

    private static async Task<OrganizationInfo> FirstAsync(IOrganizationDirectory directory, CancellationToken ct) =>
        await directory.FindAsync(Organization.FirstId, ct) ?? throw new InvalidOperationException("The first organization is missing.");

    // Cookies from before there were organizations belong to the first; anything unreadable belongs to none.
    private static async Task<OrganizationInfo?> OrganizationOfAsync(ClaimsPrincipal? user, IOrganizationDirectory directory, CancellationToken ct)
    {
        if (user is null) return null;
        var claim = user.FindFirstValue(OrganizationClaim);
        if (claim is null) return await directory.FindAsync(Organization.FirstId, ct);
        return int.TryParse(claim, out var id) ? await directory.FindAsync(id, ct) : null;
    }

    private static ClaimsPrincipal PrincipalOf(SessionMember session, OrganizationInfo organization)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, session.Member.Id.ToString()), new(ClaimTypes.Name, session.Member.Name), new(VersionClaim, session.Version.ToString()), new(OrganizationClaim, organization.Id.ToString())];
        if (session.Member.IsOwner) claims.Add(new Claim(ClaimTypes.Role, OwnerRole));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }
}
