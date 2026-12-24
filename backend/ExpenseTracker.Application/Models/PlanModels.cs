using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain.Plans;

namespace ExpenseTracker.Application.Models;

/// <summary>A plan as shown to people. MaxMembers is empty for no limit; a price is empty when it can't be bought.</summary>
public sealed record PlanDto(int Id, string Name, decimal? MonthlyPrice, decimal? YearlyPrice, int? MaxMembers, int DailyScans, IReadOnlyList<string> Parts);

/// <summary>A payment for a plan.</summary>
public sealed record PlanPaymentDto(int Id, string Plan, bool IsYearly, decimal Amount, PlanPaymentMethod Method, string Reference, string By, DateTimeOffset CreatedOn, PlanPaymentStatus Status, DateTimeOffset? DecidedOn, string? Reason, string? From, string? Until);

/// <summary>An organization's plan, use and payments. PlanId is what applies today.</summary>
public sealed record PlanPageDto(int PlanId, bool IsTrial, string? Until, bool IsLate, string? WorksUntil, int? NextPlanId, int Members, int ScansToday, IReadOnlyList<PlanDto> Plans, string? BankDetails, string TransferReference, bool CardReady, string Seller, IReadOnlyList<PlanPaymentDto> Payments);

/// <summary>The plan to go to when the paid time ends.</summary>
public sealed record NextPlanRequest(int PlanId);

/// <summary>A card payment to start.</summary>
public sealed record CardPaymentRequest(int PlanId, bool IsYearly, CardPayer? Payer);

/// <summary>Changes to a plan.</summary>
public sealed record SavePlanRequest(string? Name, decimal? MonthlyPrice, decimal? YearlyPrice, int? MaxMembers, int DailyScans, IReadOnlyList<string>? Parts);

/// <summary>Changes to the bank details.</summary>
public sealed record SaveBankDetailsRequest(string? BankDetails);

/// <summary>What the app's owner sees of an organization; never its bills.</summary>
public sealed record AdminOrganizationDto(int Id, string Name, string Plan, bool IsTrial, bool IsLate, string? Until, int? Members, int ScansToday);

/// <summary>A payment with the organization it is from.</summary>
public sealed record AdminPaymentDto(string Organization, string TransferReference, PlanPaymentDto Payment);

/// <summary>The App administration page.</summary>
public sealed record AdminPageDto(IReadOnlyList<PlanDto> Plans, string? BankDetails, bool CardReady, IReadOnlyList<AdminOrganizationDto> Organizations, IReadOnlyList<AdminPaymentDto> Payments);
