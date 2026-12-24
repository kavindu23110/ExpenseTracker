using ExpenseTracker.Application.Services;
using ExpenseTracker.Domain.Household;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.Application;

/// <summary>Registers application services.</summary>
public static class DependencyInjection
{
    /// <summary>Adds the application layer.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ITodayProvider, TodayProvider>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IItemMappingService, ItemMappingService>();
        services.AddScoped<IBillScanService, BillScanService>();
        services.AddScoped<IBillFilingService, BillFilingService>();
        services.AddScoped<CurrentOrganization>();
        services.AddScoped<CurrentMember>();
        services.AddScoped<PlanLimits>();
        services.AddScoped<PlanService>();
        services.AddScoped<OrganizationRecords>();
        services.AddScoped<BillReviewService>();
        services.AddScoped<PettyCashService>();
        services.AddScoped<SupplierBillService>();
        services.AddScoped<RecordListService>();
        services.AddScoped<SubscriptionService>();
        services.AddScoped<ReportService>();
        services.AddScoped<BankService>();
        services.AddScoped<MonthClosingService>();
        services.AddSingleton<ApprovalNotices>();
        services.AddScoped<ApprovalNoticeService>();
        services.AddSingleton<OrganizationScopes>();
        services.AddSingleton<OrganizationService>();
        services.AddScoped<CategoryService>();
        services.AddScoped<ShopService>();
        services.AddScoped<PlanningService>();
        services.AddScoped<PriceHistoryService>();
        services.AddScoped<StatisticsService>();
        services.AddScoped<WhatsAppBillService>();
        services.AddScoped<WhatsAppConfigService>();
        services.AddScoped<WhatsAppSettingsService>();
        services.AddSingleton<WhatsAppActivity>();
        services.AddScoped<PantryService>();
        services.AddScoped<BalanceService>();
        services.AddScoped<AlertService>();
        services.AddScoped<CustomChartService>();
        services.AddScoped<AuthService>();
        services.AddScoped<BrandingService>();
        services.AddScoped<EmailService>();
        services.AddScoped<ProfileService>();
        services.AddScoped<PasswordResetService>();
        services.AddScoped<JoinService>();
        services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        return services;
    }
}
