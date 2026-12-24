using ExpenseTracker.Application.Models;
using ExpenseTracker.Application.Ports;
using ExpenseTracker.Domain;
using ExpenseTracker.Domain.Household;
using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.Plans;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ExpenseTracker.Application.Services;

/// <summary>What the current organization's plan allows. The household has no plan and no limits.</summary>
public sealed class PlanLimits(IPlanStore store, CurrentOrganization organization, ITodayProvider today)
{
    private Plan? plan;

    /// <summary>The plan that applies today; null in the household.</summary>
    public async Task<Plan?> PlanAsync(CancellationToken ct)
    {
        if (!organization.Info.HasOrganizationRecords) return null;
        if (plan is not null) return plan;
        var id = (await store.OfAsync(organization.Info.Id, today.Today, ct)).PlanOn(today.Today);
        return plan = (await store.PlansAsync(ct)).Single(p => p.Id == id);
    }

    /// <summary>The parts the plan includes.</summary>
    public async Task<OrganizationPart> PartsAsync(CancellationToken ct) => (await PlanAsync(ct))?.Parts ?? OrganizationPart.None;

    /// <summary>The first plan that includes a part, by name.</summary>
    public async Task<string?> PlanWithAsync(OrganizationPart part, CancellationToken ct) => (await store.PlansAsync(ct)).FirstOrDefault(p => p.Parts.HasFlag(part))?.Name;

    /// <summary>What the owner should know about the plan; null when nothing.</summary>
    public async Task<string?> NewsAsync(CancellationToken ct)
    {
        if (!organization.Info.HasOrganizationRecords) return null;
        var of = await store.OfAsync(organization.Info.Id, today.Today, ct);
        return of.News((await store.PlansAsync(ct)).Single(p => p.Id == of.PlanId).Name, today.Today);
    }

    /// <summary>Refuses one more member than the plan allows. Members already over a new limit stay.</summary>
    public async Task RequireRoomAsync(int members, CancellationToken ct)
    {
        if (await PlanAsync(ct) is { MaxMembers: { } max } p && members >= max) throw new DomainException($"The {p.Name} plan is for up to {max} {(max == 1 ? "member" : "members")}. The owner can change the plan under Settings.");
    }
}

/// <summary>An organization's plan and payments, and what the app's owner does about them.</summary>
public sealed class PlanService(IPlanStore store, ICardPayments cards, IOrganizationDirectory directory, OrganizationScopes scopes, ITodayProvider today, TimeProvider clock, IOptions<BillOptions> options, ILogger<PlanService> logger)
{
    private const string ChangedMeanwhile = "This changed at the same moment. Look at it again.";
    private const int RecentPayments = 200;

    // ---- For an organization's owner ----

    /// <summary>An organization's plan, use and payments.</summary>
    public async Task<PlanPageDto> GetAsync(OrganizationInfo organization, int members, CancellationToken ct)
    {
        var (plans, of, now) = (await store.PlansAsync(ct), await store.OfAsync(organization.Id, today.Today, ct), today.Today);
        var id = of.PlanOn(now);
        var isPaid = id != Plan.FreeId;
        // A payment page someone left without paying is not worth showing.
        var payments = (await store.PaymentsAsync(organization.Id, ct)).Where(p => p.Method == PlanPaymentMethod.BankTransfer || p.Status != PlanPaymentStatus.Waiting).Select(ToDto).ToList();
        return new(id, of.IsTrial && isPaid, isPaid ? Day(of.PaidUntil) : null, of.IsLate(now), of.IsLate(now) ? Day(of.PaidUntil.AddDays(OrganizationPlan.GraceDays)) : null, isPaid && !of.IsLate(now) ? of.NextPlanId : null, members, await store.ScansAsync(organization.Id, now, ct),
            plans.Select(ToDto).ToList(), (await store.SettingsAsync(ct)).BankDetails, TransferReference(organization.Id), cards.IsReady, await SellerAsync(ct), payments);
    }

    /// <summary>Records a bank transfer with its slip, for the app's owner to approve.</summary>
    public async Task SendSlipAsync(int organizationId, int planId, bool yearly, UploadedFile slip, string by, CancellationToken ct)
    {
        if ((await store.SettingsAsync(ct)).BankDetails is null) throw new DomainException("Bank transfers can't be used yet.");
        var plan = await PayableAsync(organizationId, planId, ct);
        if ((await store.PaymentsAsync(organizationId, ct)).Any(p => p is { Method: PlanPaymentMethod.BankTransfer, Status: PlanPaymentStatus.Waiting })) throw new DomainException("A slip is already waiting. Take it back first to send another.");
        var type = UploadGuard.Check(slip, options.Value);
        var payment = new PlanPayment(organizationId, plan, yearly, PlanPaymentMethod.BankTransfer, NewReference(organizationId), by, clock.GetUtcNow());
        store.Add(payment, new PlanSlip(payment, type, slip.Data));
        await SaveAsync(ct);
    }

    /// <summary>Takes back a slip; false when it is not this organization's.</summary>
    public async Task<bool> CancelSlipAsync(int organizationId, int id, CancellationToken ct)
    {
        if (await store.FindPaymentAsync(id, ct) is not { Method: PlanPaymentMethod.BankTransfer } payment || payment.OrganizationId != organizationId) return false;
        payment.Cancel(clock.GetUtcNow());
        await SaveAsync(ct);
        return true;
    }

    /// <summary>Starts a card payment on the card company's page.</summary>
    public async Task<CardCheckout> StartCardAsync(int organizationId, CardPaymentRequest r, string by, CancellationToken ct)
    {
        if (!cards.IsReady) throw new DomainException("Card payments can't be used yet.");
        if (r.Payer is null || new[] { r.Payer.FirstName, r.Payer.LastName, r.Payer.Phone, r.Payer.Address, r.Payer.City }.Any(string.IsNullOrWhiteSpace)) throw new DomainException("Fill in every box. The card company asks for them.");
        var payer = r.Payer with { Email = Invite.CleanEmail(r.Payer.Email) };
        var plan = await PayableAsync(organizationId, r.PlanId, ct);
        var payment = new PlanPayment(organizationId, plan, r.IsYearly, PlanPaymentMethod.Card, NewReference(organizationId), by, clock.GetUtcNow());
        store.Add(payment);
        await SaveAsync(ct);
        return cards.Start(payment.Reference, $"{plan.Name}, 1 {(r.IsYearly ? "year" : "month")}", payment.Amount, payer);
    }

    /// <summary>Chooses the plan to go to when the paid time ends.</summary>
    public async Task GoToAsync(int organizationId, int planId, CancellationToken ct)
    {
        var plan = (await store.PlansAsync(ct)).FirstOrDefault(p => p.Id == planId) ?? throw new DomainException("Choose a plan.");
        (await store.OfAsync(organizationId, today.Today, ct)).GoTo(plan, today.Today);
        await SaveAsync(ct);
    }

    // ---- From the card company ----

    /// <summary>Handles a message from the card company; false when it is not genuine. The same message twice counts once.</summary>
    public async Task<bool> HandleAsync(IReadOnlyDictionary<string, string> sent, CancellationToken ct)
    {
        if (cards.Read(sent) is not { } message) return false;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            if (await store.FindPaymentAsync(message.Reference, ct) is not { Method: PlanPaymentMethod.Card } payment) return false;
            if (message.Result == CardResult.Paid && (message.Amount != payment.Amount || message.Currency != "LKR"))
            {
                logger.LogError("Card payment {Reference} was for {Amount} {Currency} instead of {Expected} LKR, so it was not counted.", payment.Reference, message.Amount, message.Currency, payment.Amount);
                return false;
            }

            switch (message.Result)
            {
                case CardResult.Paid when payment.Status is PlanPaymentStatus.Waiting or PlanPaymentStatus.Failed:
                    var plan = (await store.PlansAsync(ct)).Single(p => p.Id == payment.PlanId);
                    payment.Accept(await store.OfAsync(payment.OrganizationId, today.Today, ct), plan, today.Today, clock.GetUtcNow(), message.PaymentId);
                    break;
                case CardResult.Failed:
                    payment.Fail(clock.GetUtcNow());
                    break;
                case CardResult.ChargedBack:
                    payment.ChargeBack(await store.OfAsync(payment.OrganizationId, today.Today, ct), clock.GetUtcNow());
                    break;
            }

            if (await store.SaveAsync(ct)) return true;
        }

        throw new InvalidOperationException("A card payment could not be saved.");
    }

    // ---- For the app's owner ----

    /// <summary>The plans, bank details, organizations and payments.</summary>
    public async Task<AdminPageDto> AdminAsync(CancellationToken ct)
    {
        var (plans, now) = (await store.PlansAsync(ct), today.Today);
        var organizations = (await directory.ListAsync(ct)).Where(o => o.HasOrganizationRecords).ToList();
        var rows = new List<AdminOrganizationDto>();
        foreach (var o in organizations)
        {
            var of = await store.OfAsync(o.Id, now, ct);
            var id = of.PlanOn(now);
            rows.Add(new(o.Id, o.Name, plans.Single(p => p.Id == id).Name, of.IsTrial && id != Plan.FreeId, of.IsLate(now), id == Plan.FreeId ? null : Day(of.PaidUntil), await MembersAsync(o, ct), await store.ScansAsync(o.Id, now, ct)));
        }

        var names = organizations.ToDictionary(o => o.Id, o => o.Name);
        var payments = (await store.PaymentsAsync(null, ct)).Where(p => p.Method == PlanPaymentMethod.BankTransfer || p.Status != PlanPaymentStatus.Waiting).OrderBy(p => p.Status != PlanPaymentStatus.Waiting).ThenByDescending(p => p.Id).Take(RecentPayments)
            .Select(p => new AdminPaymentDto(names.GetValueOrDefault(p.OrganizationId, "Unknown"), TransferReference(p.OrganizationId), ToDto(p))).ToList();
        return new(plans.Select(ToDto).ToList(), (await store.SettingsAsync(ct)).BankDetails, cards.IsReady, rows, payments);
    }

    /// <summary>Changes a plan; false when it does not exist.</summary>
    public async Task<bool> SavePlanAsync(int id, SavePlanRequest r, CancellationToken ct)
    {
        var plans = await store.PlansAsync(ct);
        if (plans.FirstOrDefault(p => p.Id == id) is not { } plan) return false;
        plan.Change(r.Name, r.MonthlyPrice, r.YearlyPrice, r.MaxMembers, r.DailyScans, OrganizationParts.Parse(r.Parts));
        if (plans.Any(p => p != plan && string.Equals(p.Name, plan.Name, StringComparison.OrdinalIgnoreCase))) throw new DomainException("Another plan already has that name.");
        await SaveAsync(ct);
        return true;
    }

    /// <summary>Changes the bank details organizations pay to.</summary>
    public async Task SaveBankDetailsAsync(string? details, CancellationToken ct)
    {
        (await store.SettingsAsync(ct)).Change(details);
        await SaveAsync(ct);
    }

    /// <summary>Approves a slip, which adds the paid time; false when it does not exist.</summary>
    public async Task<bool> ApproveSlipAsync(int id, CancellationToken ct)
    {
        if (await store.FindPaymentAsync(id, ct) is not { Method: PlanPaymentMethod.BankTransfer } payment) return false;
        payment.Accept(await store.OfAsync(payment.OrganizationId, today.Today, ct), (await store.PlansAsync(ct)).Single(p => p.Id == payment.PlanId), today.Today, clock.GetUtcNow());
        await SaveAsync(ct);
        return true;
    }

    /// <summary>Refuses a slip with a reason; false when it does not exist.</summary>
    public async Task<bool> RefuseSlipAsync(int id, string? reason, CancellationToken ct)
    {
        if (await store.FindPaymentAsync(id, ct) is not { Method: PlanPaymentMethod.BankTransfer } payment) return false;
        payment.Refuse(reason, clock.GetUtcNow());
        await SaveAsync(ct);
        return true;
    }

    /// <summary>A slip's file; null when it is not there, or not from the organization asking.</summary>
    public async Task<PlanSlip?> SlipAsync(int id, int? organizationId, CancellationToken ct) =>
        await store.FindPaymentAsync(id, ct) is { } payment && (organizationId is null || payment.OrganizationId == organizationId) ? await store.FindSlipAsync(id, ct) : null;

    /// <summary>How many slips wait for the app's owner.</summary>
    public async Task<int> WaitingAsync(CancellationToken ct) => (await store.PaymentsAsync(null, ct)).Count(p => p is { Method: PlanPaymentMethod.BankTransfer, Status: PlanPaymentStatus.Waiting });

    // ---- Reminders ----

    /// <summary>Emails the owner 7 days and 1 day before the end, from the app owner's email account.</summary>
    public async Task RemindAsync(OrganizationInfo organization, CancellationToken ct)
    {
        var of = await store.OfAsync(organization.Id, today.Today, ct);
        if (of.TakeReminder(today.Today) is null || !await store.SaveAsync(ct)) return;
        if (of.News((await store.PlansAsync(ct)).Single(p => p.Id == of.PlanId).Name, today.Today) is not { } news) return;
        var to = await scopes.RunAsync(organization, async s => (await s.GetRequiredService<IStore<AppUser>>().ListAsync(ct)).FirstOrDefault(u => u.IsOwner)?.Email);
        if (to is null || await directory.FindAsync(Organization.FirstId, ct) is not { } first) return;
        await scopes.RunAsync(first, async s =>
        {
            var email = s.GetRequiredService<EmailService>();
            if ((await email.GetSettingsAsync(ct)) is { Configured: true, Site: var site }) await email.SendAsync(to, $"Your plan for {organization.Name}", $"{news}\n\nOpen Settings to pay: {site}/#settings/plan", ct);
        });
    }

    private async Task<Plan> PayableAsync(int organizationId, int planId, CancellationToken ct)
    {
        var plan = (await store.PlansAsync(ct)).FirstOrDefault(p => p.Id == planId) ?? throw new DomainException("Choose a plan.");
        (await store.OfAsync(organizationId, today.Today, ct)).RequirePayable(plan, today.Today);
        return plan;
    }

    private async Task<int?> MembersAsync(OrganizationInfo organization, CancellationToken ct)
    {
        try { return await scopes.RunAsync(organization, async s => (await s.GetRequiredService<IStore<AppUser>>().ListAsync(ct)).Count); }
        catch (Exception e) when (e is not OperationCanceledException) { logger.LogWarning(e, "The members of organization {Id} could not be counted.", organization.Id); return null; }
    }

    private async Task<string> SellerAsync(CancellationToken ct) => (await directory.FindAsync(Organization.FirstId, ct))?.Name ?? Organization.FirstName;

    private async Task SaveAsync(CancellationToken ct)
    {
        if (!await store.SaveAsync(ct)) throw new DomainException(ChangedMeanwhile);
    }

    private static string TransferReference(int organizationId) => $"PLAN-{organizationId}";

    private static string NewReference(int organizationId) => $"P{organizationId}-{Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(6))}";

    private static PlanDto ToDto(Plan p) => new(p.Id, p.Name, p.MonthlyPrice, p.YearlyPrice, p.MaxMembers, p.DailyScans, OrganizationParts.Of(p.Parts));

    private static PlanPaymentDto ToDto(PlanPayment p) => new(p.Id, p.PlanName, p.IsYearly, p.Amount, p.Method, p.Reference, p.By, p.CreatedOn, p.Status, p.DecidedOn, p.Reason, p.From is { } f ? Day(f) : null, p.Until is { } u ? Day(u) : null);

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd");
}
