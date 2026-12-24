using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Api;

/// <summary>Keeps members to the parts of the app the owner lets them into.</summary>
public static class AreaAccess
{
    /// <summary>Marks a route that only reads, although it is not a GET.</summary>
    private sealed record ReadsOnly;

    /// <summary>Marks a route that belongs to a feature the owner can turn off.</summary>
    private sealed record PartOf(string Feature);

    /// <summary>Starts a group of routes in an area: reading needs view access, anything else edit access.</summary>
    public static RouteGroupBuilder MapArea(this IEndpointRouteBuilder api, params AppArea[] areas)
    {
        var group = api.MapGroup("");
        group.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var reads = HttpMethods.IsGet(http.Request.Method) || http.GetEndpoint()?.Metadata.GetMetadata<ReadsOnly>() is not null;
            var needed = reads ? AccessLevel.View : AccessLevel.Edit;
            // Read fresh each time, so a change by the owner counts straight away.
            var auth = http.RequestServices.GetRequiredService<AuthService>();
            var member = AuthEndpoints.CurrentId(http.User) is { } id ? await auth.FindAsync(id, http.RequestAborted) : null;
            var feature = http.GetEndpoint()?.Metadata.GetMetadata<PartOf>()?.Feature;
            if (member is not null && feature is not null && member.FeaturesOff.Contains(feature)) return Results.Problem(detail: "The owner has turned this off for you.", statusCode: StatusCodes.Status403Forbidden);
            if (member is not null && areas.Any(a => member.Access.For(a) >= needed)) return await next(context);
            return Results.Problem(detail: reads ? "You do not have access to this. Ask the owner." : "You can view this but not change it. Ask the owner.", statusCode: StatusCodes.Status403Forbidden);
        });
        return group;
    }

    /// <summary>Closes a route, or a group of them, to members the feature is turned off for.</summary>
    public static T Needs<T>(this T routes, Feature feature) where T : IEndpointConventionBuilder => routes.WithMetadata(new PartOf(FeatureNames.Of(feature).Single()));

    /// <summary>Lets members with view access use a route that is not a GET.</summary>
    public static RouteHandlerBuilder OnlyReads(this RouteHandlerBuilder route) => route.WithMetadata(new ReadsOnly());
}
