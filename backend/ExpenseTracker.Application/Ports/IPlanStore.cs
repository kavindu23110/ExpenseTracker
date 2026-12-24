using ExpenseTracker.Domain.Plans;

namespace ExpenseTracker.Application.Ports;

/// <summary>The plans and payments of all organizations, kept with the list of them.</summary>
public interface IPlanStore
{
    /// <summary>Every plan, lowest first.</summary>
    Task<List<Plan>> PlansAsync(CancellationToken ct);

    /// <summary>An organization's plan; one that has none yet starts its trial today.</summary>
    Task<OrganizationPlan> OfAsync(int organizationId, DateOnly today, CancellationToken ct);

    /// <summary>The bank details, which can be changed and saved.</summary>
    Task<BillingSettings> SettingsAsync(CancellationToken ct);

    /// <summary>Payments, newest first: an organization's own, or everyone's.</summary>
    Task<List<PlanPayment>> PaymentsAsync(int? organizationId, CancellationToken ct);

    Task<PlanPayment?> FindPaymentAsync(int id, CancellationToken ct);
    Task<PlanPayment?> FindPaymentAsync(string reference, CancellationToken ct);
    Task<PlanSlip?> FindSlipAsync(int paymentId, CancellationToken ct);

    /// <summary>Bills an organization scanned on a day.</summary>
    Task<int> ScansAsync(int organizationId, DateOnly day, CancellationToken ct);

    /// <summary>Adds a payment, with the slip of a transfer.</summary>
    void Add(PlanPayment payment, PlanSlip? slip = null);

    /// <summary>Saves everything together; false when someone else changed the same records, which are then forgotten so they can be loaded again.</summary>
    Task<bool> SaveAsync(CancellationToken ct);
}
