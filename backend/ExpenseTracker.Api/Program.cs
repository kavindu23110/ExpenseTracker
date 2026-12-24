using ExpenseTracker.Api;
using ExpenseTracker.Application;
using ExpenseTracker.Application.Services;
using ExpenseTracker.Infrastructure;
using ExpenseTracker.Infrastructure.Payments;
using ExpenseTracker.Infrastructure.Seed;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using System.Threading.Channels;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<BillOptions>(builder.Configuration.GetSection(BillOptions.Section));
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddSingleton(Channel.CreateUnbounded<WhatsAppDelivery>());
builder.Services.AddHostedService<WhatsAppWorker>();
builder.Services.AddHostedService<AlertWorker>();
// Past this many waiting, further requests are dropped.
builder.Services.AddSingleton(Channel.CreateBounded<ResetAsked>(new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropWrite }));
builder.Services.AddHostedService<ResetWorker>();
builder.Services.AddHostedService<ApprovalWorker>();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "expense-session";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    // A private hostname is plain HTTP in the browser, inside the encrypted WARP connection.
    if (builder.Configuration.GetValue("Auth:SecureCookie", !builder.Environment.IsDevelopment())) o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromDays(14);
    o.SlidingExpiration = true;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
    o.Events.OnValidatePrincipal = AuthEndpoints.CheckSessionAsync;
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    foreach (var limit in new[] { AuthEndpoints.SignInLimit, AuthEndpoints.JoinLimit, AuthEndpoints.PasswordLimit, AuthEndpoints.OrganizationLimit })
        o.AddFixedWindowLimiter(limit, l => { l.PermitLimit = builder.Configuration.GetValue("Auth:AttemptsPerMinute", 10); l.Window = TimeSpan.FromMinutes(1); });
    // Asked while someone types, so it allows more.
    o.AddFixedWindowLimiter(AuthEndpoints.NameCheckLimit, l => { l.PermitLimit = 120; l.Window = TimeSpan.FromMinutes(1); });
});

var app = builder.Build();

await app.Services.GetRequiredService<OrganizationStartup>().RunAsync();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapAuthEndpoints();
app.MapProfileEndpoints();
app.MapBillEndpoints();
app.MapPlanEndpoints();
if (app.Environment.IsDevelopment() && app.Services.GetRequiredService<IOptions<PayHereOptions>>().Value.Pretend) app.MapPretendCardPage();
app.MapWhatsAppEndpoints();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();
