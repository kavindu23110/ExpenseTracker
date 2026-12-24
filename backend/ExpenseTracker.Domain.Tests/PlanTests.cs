using ExpenseTracker.Domain.Organizations;
using ExpenseTracker.Domain.Plans;

namespace ExpenseTracker.Domain.Tests;

public class PlanTests
{
    private static readonly DateOnly Start = new(2027, 1, 1);
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly TrialEnd = Start.AddDays(29);
    private static readonly Plan Free = new(Plan.FreeId, "Free", 3, 5, OrganizationPart.None);

    private static Plan Priced(int id, decimal monthly, decimal yearly)
    {
        var plan = new Plan(id, id == Plan.BusinessId ? "Business" : "Professional", null, 30, OrganizationPart.PettyCash);
        plan.Change(plan.Name, monthly, yearly, null, 30, plan.Parts);
        return plan;
    }

    private static readonly Plan Business = Priced(Plan.BusinessId, 3000, 30000);
    private static readonly Plan Professional = Priced(Plan.ProfessionalId, 6000, 60000);

    /// <summary>On a paid plan from the day after an unused trial.</summary>
    private static OrganizationPlan Paid(Plan plan, DateOnly from)
    {
        var of = new OrganizationPlan(2, from.AddDays(-60));
        of.Pay(plan, plan.PriceFor(false), false, from);
        return of;
    }

    [Fact]
    public void A_trial_gives_the_highest_plan_for_thirty_days_and_then_the_free_one()
    {
        var of = new OrganizationPlan(2, Start);
        Assert.Equal(Plan.ProfessionalId, of.PlanOn(Start));
        Assert.Equal(Plan.ProfessionalId, of.PlanOn(TrialEnd));
        // A trial has no extra days.
        Assert.Equal(Plan.FreeId, of.PlanOn(TrialEnd.AddDays(1)));
        Assert.False(of.IsLate(TrialEnd.AddDays(1)));
    }

    [Fact]
    public void Paying_during_the_trial_keeps_its_days_but_they_never_become_credit()
    {
        var of = new OrganizationPlan(2, Start);
        of.Pay(Business, 3000, false, Start);
        Assert.Equal((Plan.BusinessId, new DateOnly(2027, 2, 28)), (of.PlanOn(Start), of.PaidUntil));
        of.Pay(Professional, 6000, false, Start);
        // January, and at most the 3000 paid before, which is half a month.
        Assert.InRange(of.PaidUntil.DayNumber, new DateOnly(2027, 2, 14).DayNumber, new DateOnly(2027, 2, 15).DayNumber);
    }

    [Fact]
    public void Paying_again_adds_to_the_end()
    {
        var of = Paid(Business, Start);
        Assert.Equal(new DateOnly(2027, 1, 31), of.PaidUntil);
        Assert.Equal((new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28)), of.Pay(Business, 3000, false, new(2027, 1, 20)));
        of.Pay(Business, 30000, true, new(2027, 1, 20));
        Assert.Equal(new DateOnly(2028, 2, 29), of.PaidUntil);
    }

    [Fact]
    public void A_late_payment_has_seven_days_and_continues_where_the_plan_ended()
    {
        var of = Paid(Business, Start);
        Assert.True(of.IsLate(new(2027, 2, 7)));
        Assert.Equal(Plan.BusinessId, of.PlanOn(new(2027, 2, 7)));
        Assert.Equal(Plan.FreeId, of.PlanOn(new(2027, 2, 8)));
        of.Pay(Business, 3000, false, new(2027, 2, 5));
        Assert.Equal(new DateOnly(2027, 2, 28), of.PaidUntil);

        var lapsed = Paid(Business, Start);
        Assert.Equal((new DateOnly(2027, 3, 10), new DateOnly(2027, 4, 9)), lapsed.Pay(Business, 3000, false, new(2027, 3, 10)));
    }

    [Fact]
    public void Moving_up_starts_at_once_and_unused_days_become_credit()
    {
        var of = Paid(Business, Start);
        // 16 of 31 days are left, worth 1548; that buys 8 days of a 31-day month at 6000.
        var (from, until) = of.Pay(Professional, 6000, false, new(2027, 1, 16));
        Assert.Equal((new DateOnly(2027, 1, 16), new DateOnly(2027, 2, 15).AddDays(8)), (from, until));
        Assert.Equal(Plan.ProfessionalId, of.PlanOn(new(2027, 1, 16)));
    }

    [Fact]
    public void Moving_down_waits_for_the_end_of_the_paid_time()
    {
        var of = Paid(Professional, Start);
        of.GoTo(Business, new(2027, 1, 10));
        Assert.Throws<DomainException>(() => of.RequirePayable(Business, new(2027, 1, 10)));
        Assert.Equal(Plan.ProfessionalId, of.PlanOn(new(2027, 1, 31)));
        Assert.Equal(Plan.BusinessId, of.PlanOn(new(2027, 2, 1)));
        of.Pay(Business, 3000, false, new(2027, 2, 3));
        Assert.Equal((Plan.BusinessId, new DateOnly(2027, 2, 28)), (of.PlanOn(new(2027, 2, 3)), of.PaidUntil));

        var stopped = Paid(Professional, Start);
        stopped.GoTo(Free, new(2027, 1, 10));
        Assert.Equal(Plan.FreeId, stopped.PlanOn(new(2027, 2, 1)));
        stopped.GoTo(Professional, new(2027, 1, 11));
        Assert.Null(stopped.NextPlanId);
        Assert.Throws<DomainException>(() => Paid(Business, Start).GoTo(Professional, new(2027, 1, 10)));
        Assert.Throws<DomainException>(() => new OrganizationPlan(2, Start).GoTo(Free, Start));
    }

    [Fact]
    public void Money_for_a_lower_plan_that_arrives_late_is_never_lost()
    {
        var of = Paid(Professional, Start);
        // 3000 is half of what a month of the higher plan costs.
        of.Pay(Business, 3000, false, new(2027, 1, 10));
        Assert.Equal((Plan.ProfessionalId, new DateOnly(2027, 2, 15)), (of.PlanOn(new(2027, 1, 10)), of.PaidUntil));
    }

    [Fact]
    public void Reminders_go_out_seven_days_and_one_day_before_once_each()
    {
        var of = Paid(Business, Start);
        Assert.Null(of.TakeReminder(new(2027, 1, 23)));
        Assert.Equal(7, of.TakeReminder(new(2027, 1, 24)));
        Assert.Null(of.TakeReminder(new(2027, 1, 29)));
        Assert.Equal(1, of.TakeReminder(new(2027, 1, 30)));
        Assert.Null(of.TakeReminder(new(2027, 1, 31)));
        of.Pay(Business, 3000, false, new(2027, 1, 31));
        Assert.Null(of.TakeReminder(new(2027, 2, 1)));
        Assert.Equal(7, of.TakeReminder(new(2027, 2, 22)));
        Assert.Contains("2027-02-28", of.News("Business", new(2027, 2, 22)));
        Assert.Contains("by 2027-03-07", of.News("Business", new(2027, 3, 1)));
    }

    [Fact]
    public void A_plan_without_a_price_cannot_be_bought()
    {
        var plan = new Plan(Plan.BusinessId, "Business", 15, 30, OrganizationPart.PettyCash);
        Assert.Throws<DomainException>(() => new PlanPayment(2, plan, false, PlanPaymentMethod.Card, "A", "Olga", Now));
        plan.Change("Business", 1500, null, 15, 30, plan.Parts);
        Assert.Equal(1500, new PlanPayment(2, plan, false, PlanPaymentMethod.Card, "A", "Olga", Now).Amount);
        Assert.Throws<DomainException>(() => plan.PriceFor(yearly: true));
        Assert.Throws<DomainException>(() => plan.Change("Business", 0, null, 15, 30, plan.Parts));
        Assert.Throws<DomainException>(() => new Plan(Plan.FreeId, "Free", 3, 5, OrganizationPart.None).Change("Free", 10, null, 3, 5, OrganizationPart.None));
    }

    [Fact]
    public void A_payment_counts_once_and_a_reversed_one_takes_its_days_back()
    {
        var of = new OrganizationPlan(2, Start.AddDays(-60));
        var card = new PlanPayment(2, Business, false, PlanPaymentMethod.Card, "A", "Olga", Now);
        card.Fail(Now);
        // A second try on the card company's page can still go through.
        card.Accept(of, Business, Start, Now, "77");
        Assert.Throws<DomainException>(() => card.Accept(of, Business, Start, Now, "77"));
        card.Fail(Now);
        Assert.Equal((PlanPaymentStatus.Paid, new DateOnly(2027, 1, 31)), (card.Status, of.PaidUntil));
        card.ChargeBack(of, Now);
        card.ChargeBack(of, Now);
        Assert.Equal((PlanPaymentStatus.ChargedBack, new DateOnly(2026, 12, 31)), (card.Status, of.PaidUntil));

        var slip = new PlanPayment(2, Business, false, PlanPaymentMethod.BankTransfer, "B", "Olga", Now);
        Assert.Throws<DomainException>(() => slip.Refuse(" ", Now));
        slip.Refuse("Wrong amount", Now);
        Assert.Throws<DomainException>(() => slip.Accept(of, Business, Start, Now));
        Assert.Throws<DomainException>(() => slip.Cancel(Now));
    }
}
