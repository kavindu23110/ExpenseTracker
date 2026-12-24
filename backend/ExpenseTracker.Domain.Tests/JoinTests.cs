using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Domain.Tests;

public class JoinTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void An_invitation_accepts_only_its_own_token_until_it_expires()
    {
        var token = Invite.NewToken();
        var invite = new Invite(" someone@example.com ", token, Now);

        Assert.Equal("someone@example.com", invite.Email);
        Assert.DoesNotContain(token, invite.TokenHash);
        Assert.True(invite.Accepts(token, Now.AddDays(Invite.DaysOpen).AddSeconds(-1)));
        Assert.False(invite.Accepts(token, Now.AddDays(Invite.DaysOpen)));
        Assert.False(invite.Accepts(Invite.NewToken(), Now));
        Assert.False(invite.Accepts(invite.TokenHash, Now));
        Assert.False(invite.Accepts(null, Now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not an address")]
    [InlineData("Name <someone@example.com>")]
    [InlineData("a@example.com, b@example.com")]
    [InlineData("a@example.com\r\nBcc: b@example.com")]
    public void An_invitation_needs_one_plain_email_address(string? email) =>
        Assert.Throws<DomainException>(() => new Invite(email, Invite.NewToken(), Now));

    [Fact]
    public void A_request_to_join_needs_a_name()
    {
        Assert.Equal("Nimal", new JoinRequest(" Nimal ", "hash", Now).Name);
        Assert.Throws<DomainException>(() => new JoinRequest(" ", "hash", Now));
    }
}
