using System.Threading.Channels;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Household;
using Microsoft.AspNetCore.Authorization;

namespace ExpenseTracker.Api;

/// <summary>The public address WhatsApp delivers messages to; it answers straight away and works through them in the background.</summary>
public static class WhatsAppEndpoints
{
    /// <summary>Maps the webhook.</summary>
    public static void MapWhatsAppEndpoints(this WebApplication app)
    {
        // The first organization's address has no number, as it was there before the others.
        foreach (var (path, first) in new[] { ("/api/whatsapp/webhook", true), ("/api/whatsapp/webhook/{organizationId:int}", false) })
        {
            app.MapGet(path, async (HttpRequest r, IOrganizationDirectory directory, OrganizationScopes scopes, CancellationToken ct) =>
            {
                var (_, o) = await ConfigAsync(IdIn(r, first), directory, scopes, ct);
                return o.IsConfigured && r.Query["hub.mode"] == "subscribe" && r.Query["hub.verify_token"] == o.VerifyToken
                    ? Results.Text(r.Query["hub.challenge"].ToString())
                    : Results.StatusCode(StatusCodes.Status403Forbidden);
            });

            app.MapPost(path, async (HttpRequest r, IOrganizationDirectory directory, OrganizationScopes scopes, Channel<WhatsAppDelivery> queue, WhatsAppActivity activity, CancellationToken ct) =>
            {
                var (organization, o) = await ConfigAsync(IdIn(r, first), directory, scopes, ct);
                if (organization is null || !o.IsConfigured) return Results.NotFound();
                using var buffer = new MemoryStream();
                await r.Body.CopyToAsync(buffer, ct);
                var body = buffer.ToArray();
                if (!WhatsAppWebhook.IsSigned(body, r.Headers["X-Hub-Signature-256"], o.AppSecret)) return Results.Unauthorized();
                activity.Received(organization.Id, DateTimeOffset.UtcNow);
                foreach (var message in WhatsAppWebhook.Parse(body)) await queue.Writer.WriteAsync(new WhatsAppDelivery(organization, message), ct);
                return Results.Ok();
            });
        }

        var owner = new AuthorizeAttribute { Roles = AuthEndpoints.OwnerRole };
        app.MapGet("/api/settings/whatsapp", (WhatsAppSettingsService s, CancellationToken ct) => s.GetStatusAsync(ct)).RequireAuthorization(owner);
        app.MapPut("/api/settings/whatsapp", async (SaveWhatsAppConfigRequest r, WhatsAppConfigService s, CancellationToken ct) => { await s.SaveAsync(r, ct); return Results.NoContent(); }).RequireAuthorization(owner);
        app.MapDelete("/api/settings/whatsapp", async (WhatsAppConfigService s, CancellationToken ct) => { await s.ClearAsync(ct); return Results.NoContent(); }).RequireAuthorization(owner);
        app.MapPost("/api/settings/whatsapp/check", (WhatsAppSettingsService s, CancellationToken ct) => s.CheckConnectionAsync(ct)).RequireAuthorization(owner);
        app.MapPost("/api/settings/whatsapp/test-message", (WhatsAppTestRequest r, WhatsAppSettingsService s, CancellationToken ct) => s.SendTestAsync(r.Number, ct)).RequireAuthorization(owner);
    }

    private static int IdIn(HttpRequest r, bool first) => first ? Organization.FirstId : int.Parse((string)r.RouteValues["organizationId"]!);

    private static async Task<(OrganizationInfo? Organization, WhatsAppOptions Options)> ConfigAsync(int id, IOrganizationDirectory directory, OrganizationScopes scopes, CancellationToken ct) =>
        await directory.FindAsync(id, ct) is { } organization
            ? (organization, await scopes.RunAsync(organization, s => s.GetRequiredService<WhatsAppConfigService>().GetAsync(ct)))
            : (null, new WhatsAppOptions());
}

/// <summary>Handles delivered messages one at a time, because reading a bill can take minutes.</summary>
public sealed class WhatsAppWorker(Channel<WhatsAppDelivery> queue, OrganizationScopes scopes, ILogger<WhatsAppWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var delivery in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await scopes.RunAsync(delivery.Organization, s => s.GetRequiredService<WhatsAppBillService>().ProcessAsync(delivery.Message, stoppingToken));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "A WhatsApp message could not be handled.");
            }
        }
    }
}
