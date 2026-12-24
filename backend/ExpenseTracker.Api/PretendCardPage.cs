using System.Net;
using System.Text;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Infrastructure.Payments;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Api;

/// <summary>A pretend card company for trying payments on a developer's computer. Mapped only in Development, and only when it is turned on.</summary>
public static class PretendCardPage
{
    /// <summary>Maps the payment page and its two answers.</summary>
    public static void MapPretendCardPage(this IEndpointRouteBuilder app)
    {
        app.MapPost(PayHereOptions.PretendPath, async (HttpRequest http, CancellationToken ct) =>
        {
            var form = await http.ReadFormAsync(ct);
            string Text(string name) => WebUtility.HtmlEncode(form[name].ToString());
            var page = new StringBuilder("<!doctype html><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\"><title>Pretend card payment</title><body style=\"font:16px system-ui;max-width:28rem;margin:3rem auto;padding:0 1rem\">")
                .Append($"<h1>Pretend card payment</h1><p>No money moves here. This page is only for trying the app on this computer.</p><p><strong>{Text("items")}</strong><br>{Text("currency")} {Text("amount")}</p><form method=\"post\" action=\"{PayHereOptions.PretendPath}/answer\">");
            foreach (var name in new[] { "order_id", "amount", "currency" }) page.Append($"<input type=\"hidden\" name=\"{name}\" value=\"{Text(name)}\">");
            page.Append("<button name=\"status\" value=\"2\">Pay</button> <button name=\"status\" value=\"-2\">Decline</button></form>");
            return Results.Content(page.ToString(), "text/html; charset=utf-8");
        });
        app.MapPost($"{PayHereOptions.PretendPath}/answer", async (HttpRequest http, PlanService plans, IOptions<PayHereOptions> options, CancellationToken ct) =>
        {
            var form = await http.ReadFormAsync(ct);
            var message = new Dictionary<string, string>
            {
                ["merchant_id"] = options.Value.MerchantId!,
                ["order_id"] = form["order_id"].ToString(),
                ["payment_id"] = $"pretend-{Guid.NewGuid():N}",
                ["payhere_amount"] = form["amount"].ToString(),
                ["payhere_currency"] = form["currency"].ToString(),
                ["status_code"] = form["status"].ToString(),
            };
            message["md5sig"] = PayHerePayments.Sign(message, options.Value.MerchantSecret!);
            await plans.HandleAsync(message, ct);
            return Results.Redirect($"{options.Value.Site!.TrimEnd('/')}/#settings/plan");
        });
    }
}
