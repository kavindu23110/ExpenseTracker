using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain.Plans;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Infrastructure.Persistence;

/// <inheritdoc />
public sealed class PlanStore(DirectoryDbContext db) : IPlanStore
{
    /// <inheritdoc />
    public Task<List<Plan>> PlansAsync(CancellationToken ct) => db.Plans.OrderBy(p => p.Id).ToListAsync(ct);

    /// <inheritdoc />
    public async Task<OrganizationPlan> OfAsync(int organizationId, DateOnly today, CancellationToken ct)
    {
        if (await db.OrganizationPlans.FirstOrDefaultAsync(p => p.OrganizationId == organizationId, ct) is { } found) return found;
        var trial = new OrganizationPlan(organizationId, today);
        db.OrganizationPlans.Add(trial);
        try
        {
            await db.SaveChangesAsync(ct);
            return trial;
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Another request started it at the same moment.
            db.Entry(trial).State = EntityState.Detached;
            return await db.OrganizationPlans.SingleAsync(p => p.OrganizationId == organizationId, ct);
        }
    }

    /// <inheritdoc />
    public async Task<BillingSettings> SettingsAsync(CancellationToken ct) => await db.BillingSettings.SingleAsync(ct);

    /// <inheritdoc />
    public Task<List<PlanPayment>> PaymentsAsync(int? organizationId, CancellationToken ct) => db.PlanPayments.Where(p => organizationId == null || p.OrganizationId == organizationId).OrderByDescending(p => p.Id).ToListAsync(ct);

    /// <inheritdoc />
    public Task<PlanPayment?> FindPaymentAsync(int id, CancellationToken ct) => db.PlanPayments.FirstOrDefaultAsync(p => p.Id == id, ct);

    /// <inheritdoc />
    public Task<PlanPayment?> FindPaymentAsync(string reference, CancellationToken ct) => db.PlanPayments.FirstOrDefaultAsync(p => p.Reference == reference, ct);

    /// <inheritdoc />
    public Task<PlanSlip?> FindSlipAsync(int paymentId, CancellationToken ct) => db.PlanSlips.AsNoTracking().FirstOrDefaultAsync(s => s.PaymentId == paymentId, ct);

    /// <inheritdoc />
    public Task<int> ScansAsync(int organizationId, DateOnly day, CancellationToken ct) => db.Organizations.Where(o => o.Id == organizationId && o.ScansOn == day).Select(o => o.Scans).FirstOrDefaultAsync(ct);

    /// <inheritdoc />
    public void Add(PlanPayment payment, PlanSlip? slip = null)
    {
        db.PlanPayments.Add(payment);
        if (slip is not null) db.PlanSlips.Add(slip);
    }

    /// <inheritdoc />
    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
