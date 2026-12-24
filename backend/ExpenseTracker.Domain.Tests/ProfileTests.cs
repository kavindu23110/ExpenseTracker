using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Domain.Tests;

public class ProfileTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Fact]
    public void A_password_link_works_only_with_its_token_for_an_hour()
    {
        var token = LinkToken.New();
        var reset = new PasswordReset(1, token, Now);

        Assert.True(reset.Accepts(token, Now.AddMinutes(59)));
        Assert.False(reset.Accepts(token, Now.AddHours(1)));
        Assert.False(reset.Accepts(LinkToken.New(), Now));
        Assert.True(reset.JustSent(Now.AddSeconds(59)));
        Assert.False(reset.JustSent(Now.AddMinutes(1)));
    }

    [Fact]
    public void Leaving_clears_personal_details_but_keeps_the_name()
    {
        var member = new AppUser("Nimal", "hash", isOwner: false);
        member.ChangeEmail(" nimal@example.com ");
        member.PhotoChanged(Now);
        member.LinkWhatsApp("0771234567");
        Assert.Equal("nimal@example.com", member.Email);

        member.Remove();

        Assert.Equal("Nimal", member.Name);
        Assert.Null(member.Email);
        Assert.Null(member.PhotoChangedOn);
        Assert.Null(member.WhatsAppNumber);
        Assert.Throws<DomainException>(() => new AppUser("Owner", "hash", isOwner: true).Remove());
    }

    [Fact]
    public void A_photo_must_be_a_small_enough_picture()
    {
        Assert.Equal("image/png", new MemberPhoto(1, Png).Type);
        Assert.Throws<DomainException>(() => new MemberPhoto(1, "%PDF-1.7"u8.ToArray()));
        Assert.Throws<DomainException>(() => new MemberPhoto(1, [.. Png, .. new byte[Picture.MaxBytes]]));
    }

    [Theory]
    [InlineData("http://172.30.0.50:3000/some/page?x=1#y", "http://172.30.0.50:3000")]
    [InlineData("https://bills.example.com", "https://bills.example.com")]
    public void Links_open_the_site_itself(string entered, string kept)
    {
        var config = new EmailConfig();
        config.ChangeSite(entered);
        Assert.Equal(kept, config.SiteAddress);
        Assert.Throws<DomainException>(() => config.ChangeSite("javascript:alert(1)"));
        Assert.Throws<DomainException>(() => config.ChangeSite(null));
    }
}
