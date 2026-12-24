namespace ExpenseTracker.Domain.Plans;

/// <summary>The plan an organization is on, and until when it is paid. What it can use is always worked out for a day, so nothing has to run at the end.</summary>
public sealed class OrganizationPlan
{
    public const int TrialDays = 30;
    public const int GraceDays = 7;

    private OrganizationPlan() { }

    /// <summary>Starts an organization with a trial of the highest plan.</summary>
    public OrganizationPlan(int organizationId, DateOnly today) => (OrganizationId, PlanId, PaidUntil, IsTrial) = (organizationId, Plan.ProfessionalId, today.AddDays(TrialDays - 1), true);

    public int OrganizationId { get; private set; }
    public int PlanId { get; private set; }

    /// <summary>The last day that is paid for, or of the trial.</summary>
    public DateOnly PaidUntil { get; private set; }
    public bool IsTrial { get; private set; }

    /// <summary>A lower plan that starts when the paid time ends.</summary>
    public int? NextPlanId { get; private set; }

    /// <summary>What a day of the paid time cost, for the credit when moving up.</summary>
    public decimal PerDay { get; private set; }

    /// <summary>The last reminder sent: how many days before which end.</summary>
    public DateOnly? RemindedFor { get; private set; }
    public int? RemindedDays { get; private set; }

    /// <summary>Stops two payments from being added at the same time.</summary>
    public byte[] Version { get; private set; } = [];

    /// <summary>True after the paid time, while the plan still works.</summary>
    public bool IsLate(DateOnly day) => day > PaidUntil && !IsTrial && NextPlanId != Plan.FreeId && PlanId != Plan.FreeId && day <= PaidUntil.AddDays(GraceDays);

    /// <summary>The plan that applies on a day.</summary>
    public int PlanOn(DateOnly day) => day <= PaidUntil ? PlanId : IsLate(day) ? NextPlanId ?? PlanId : Plan.FreeId;

    /// <summary>Refuses a plan that can't be paid for on a day.</summary>
    public void RequirePayable(Plan plan, DateOnly day)
    {
        if (plan.Id == Plan.FreeId) throw new DomainException("The free plan needs no payment.");
        if (!IsTrial && day <= PaidUntil && plan.Id < PlanId) throw new DomainException($"This organization has a higher plan until {PaidUntil:yyyy-MM-dd}. Change to {plan.Name} first, and pay for it when it starts.");
    }

    /// <summary>Adds paid time and returns the days it covers. Trial days that are left are kept, and unused days of a lower plan become extra days.</summary>
    public (DateOnly From, DateOnly Until) Pay(Plan plan, decimal amount, bool yearly, DateOnly day)
    {
        var (now, left) = (PlanOn(day), Math.Max(0, PaidUntil.DayNumber - day.DayNumber + 1));
        // What the days that are left cost; trial days cost nothing.
        var credit = IsTrial ? 0 : left * PerDay;
        DateOnly from, until;
        if (!IsTrial && left > 0 && plan.Id < PlanId && PerDay > 0)
        {
            // Started before moving to a higher plan and paid after it: the money buys days of the higher one.
            (from, until) = (PaidUntil.AddDays(1), PaidUntil.AddDays(WholeDays(amount / PerDay)));
            PaidUntil = until;
            return (from, until);
        }

        if (IsTrial && left > 0) (from, until) = (day, Add(PaidUntil, yearly));
        else if (now != Plan.FreeId && plan.Id <= now) (from, until) = (PaidUntil.AddDays(1), Add(PaidUntil, yearly));
        else
        {
            (from, until) = (day, Add(day.AddDays(-1), yearly));
            until = until.AddDays(WholeDays(credit * (until.DayNumber - from.DayNumber + 1) / amount));
        }

        // Spread over the free days too, so they never turn into credit.
        PerDay = Math.Round((credit + amount) / (until.DayNumber - day.DayNumber + 1), 4);
        (PlanId, PaidUntil, IsTrial, NextPlanId) = (plan.Id, until, false, null);
        return (from, until);
    }

    /// <summary>Takes back the days of a payment that was reversed.</summary>
    public void TakeBack(DateOnly from, DateOnly until) => PaidUntil = PaidUntil.AddDays(from.DayNumber - until.DayNumber - 1);

    /// <summary>What the owner should know about the plan on a day; null when nothing.</summary>
    public string? News(string planName, DateOnly day)
    {
        if (IsLate(day)) return $"The {planName} plan was paid until {PaidUntil:yyyy-MM-dd}. Pay by {PaidUntil.AddDays(GraceDays):yyyy-MM-dd} to keep it.";
        if (PlanId == Plan.FreeId || NextPlanId == Plan.FreeId || PaidUntil.DayNumber - day.DayNumber is < 0 or > 7) return null;
        return IsTrial ? $"The {planName} trial ends on {PaidUntil:yyyy-MM-dd}. After that the free plan applies, and nothing is deleted."
            : $"The {planName} plan is paid until {PaidUntil:yyyy-MM-dd}. Pay for more time to keep it.";
    }

    /// <summary>Chooses the lower plan to go to when the paid time ends; the current one takes that back.</summary>
    public void GoTo(Plan next, DateOnly day)
    {
        if (IsTrial || day > PaidUntil || PlanId == Plan.FreeId) throw new DomainException("There is no paid plan to change.");
        if (next.Id > PlanId) throw new DomainException("A higher plan starts once it is paid.");
        NextPlanId = next.Id == PlanId ? null : next.Id;
    }

    /// <summary>The reminder to send on a day: 7 or 1 days before the end; null when there is none or it was sent.</summary>
    public int? TakeReminder(DateOnly day)
    {
        var left = PaidUntil.DayNumber - day.DayNumber;
        if (PlanId == Plan.FreeId || left is < 0 or > 7 || NextPlanId == Plan.FreeId) return null;
        var stage = left <= 1 ? 1 : 7;
        if (RemindedFor == PaidUntil && RemindedDays <= stage) return null;
        (RemindedFor, RemindedDays) = (PaidUntil, stage);
        return stage;
    }

    // The price of a day is rounded, which must not cost a day.
    private static int WholeDays(decimal days) => (int)Math.Floor(days + 0.01m);

    // The last day of a month leads to the last day of the next, so no days are lost after February.
    private static DateOnly Add(DateOnly until, bool yearly)
    {
        var next = until.AddMonths(yearly ? 12 : 1);
        return until.Day == DateTime.DaysInMonth(until.Year, until.Month) ? new DateOnly(next.Year, next.Month, DateTime.DaysInMonth(next.Year, next.Month)) : next;
    }
}
