using ExpenseTracker.Domain.Records;

namespace ExpenseTracker.Domain.Tests;

public class BankAndMonthTests
{
    private static readonly DateOnly Day = new(2026, 12, 24);
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_bank_line_is_matched_or_set_aside_but_never_both()
    {
        var line = new BankLine(Day, "  CARD   PAYMENT ", -100.004m, 1, "Olga", Now);
        Assert.Equal(("CARD PAYMENT", -100m), (line.Description, line.Amount));
        line.Match(5, null, "Olga");
        line.Ignore(" Bank fee ", "Ann");
        Assert.Equal((null, "Bank fee", "Ann"), (line.PaymentId, line.IgnoredReason, line.DecidedBy));
        line.Match(null, 7, "Olga");
        Assert.Equal((7, null), (line.MovementId, line.IgnoredReason));
        line.Clear();
        Assert.Null(line.MovementId);
        Assert.Throws<DomainException>(() => line.Ignore(" ", "Ann"));
        Assert.Throws<DomainException>(() => new BankLine(Day, "Nothing", 0.001m, 1, "Olga", Now));
        Assert.Equal(BankLine.MaxDescriptionLength, BankLine.CleanDescription(new string('x', 500)).Length);
    }

    [Theory]
    [InlineData(2026, 11, true)]
    [InlineData(2025, 12, true)]
    [InlineData(2026, 12, false)]
    [InlineData(2027, 1, false)]
    public void Only_a_month_that_is_over_can_be_closed(int year, int month, bool allowed)
    {
        MonthClosing Close() => new(new DateOnly(year, month, 15), Day, "Olga", Now);
        if (allowed) Assert.Equal(new DateOnly(year, month, 1), Close().Month);
        else Assert.Throws<DomainException>(Close);
    }

    [Fact]
    public void Opening_a_month_again_needs_a_reason()
    {
        var closing = new MonthClosing(new(2026, 11, 1), Day, "Olga", Now);
        Assert.Throws<DomainException>(() => closing.Reopen(" ", "Olga", Now));
        closing.Reopen("Late invoice ", "Olga", Now);
        Assert.Equal(("Late invoice", "Olga"), (closing.Reason, closing.ReopenedBy));
    }
}
