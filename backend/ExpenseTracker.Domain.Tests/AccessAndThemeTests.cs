using ExpenseTracker.Domain.Household;

namespace ExpenseTracker.Domain.Tests;

public class AccessAndThemeTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    [Fact]
    public void A_member_can_edit_everything_until_the_owner_limits_an_area()
    {
        var member = new AppUser("Nimal", "hash", isOwner: false);
        Assert.All(Enum.GetValues<AppArea>(), a => Assert.Equal(AccessLevel.Edit, member.AccessTo(a)));

        member.ChangeAccess(AccessLevel.None, AccessLevel.View, AccessLevel.Edit);

        Assert.Equal(AccessLevel.None, member.AccessTo(AppArea.Expenses));
        Assert.Equal(AccessLevel.View, member.AccessTo(AppArea.Budgets));
        Assert.Equal(AccessLevel.Edit, member.AccessTo(AppArea.Shopping));
    }

    [Fact]
    public void The_owner_cannot_be_limited_and_levels_must_exist()
    {
        Assert.Throws<DomainException>(() => new AppUser("Owner", "hash", isOwner: true).ChangeAccess(AccessLevel.None, AccessLevel.None, AccessLevel.None));
        Assert.Throws<DomainException>(() => new AppUser("Nimal", "hash", isOwner: false).ChangeAccess((AccessLevel)3, AccessLevel.View, AccessLevel.View));
    }

    [Fact]
    public void The_owner_can_turn_features_off_for_a_member()
    {
        var member = new AppUser("Nimal", "hash", isOwner: false);
        Assert.True(member.Has(Feature.ScanBills));

        member.TurnOff(FeatureNames.Parse(["scanBills", "pantry"]));

        Assert.False(member.Has(Feature.ScanBills));
        Assert.True(member.Has(Feature.Statistics));
        Assert.Equal(["scanBills", "pantry"], FeatureNames.Of(member.FeaturesOff));
        Assert.Throws<DomainException>(() => FeatureNames.Parse(["none"]));
        Assert.Throws<DomainException>(() => FeatureNames.Parse(["3"]));
        Assert.Throws<DomainException>(() => new AppUser("Owner", "hash", isOwner: true).TurnOff(Feature.Pantry));
    }

    [Fact]
    public void Changing_a_password_ends_earlier_sessions_and_a_rename_does_not()
    {
        var member = new AppUser("Nimal", "hash", isOwner: false);
        member.Rename(" Nimal P ");
        Assert.Equal("Nimal P", member.Name);
        Assert.Equal(0, member.SessionVersion);
        Assert.Throws<DomainException>(() => member.Rename(" "));

        member.ChangePassword("new hash");
        Assert.Equal(1, member.SessionVersion);
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#43184c;}")]
    [InlineData("url(http://x)")]
    public void A_theme_colour_must_be_six_hex_digits(string colour) => Assert.Throws<DomainException>(() => new AppUser("Nimal", "hash", false).ChangeTheme(colour, null));

    [Fact]
    public void A_theme_colour_can_be_chosen_and_cleared()
    {
        var member = new AppUser("Nimal", "hash", false);
        member.ChangeTheme(" #12ABEF ", null);
        Assert.Equal("#12abef", member.MainColour);
        member.ChangeTheme("", null);
        Assert.Null(member.MainColour);
    }

    [Fact]
    public void Branding_takes_a_picture_only_and_a_blank_name_goes_back_to_the_default()
    {
        var branding = new Branding();
        branding.Change(" Our home ", null, null);
        Assert.Equal("Our home", branding.Name);
        branding.Change(" ", null, null);
        Assert.Equal(Branding.DefaultName, branding.Name);

        branding.ChangeLogo(Png);
        Assert.Equal("image/png", branding.LogoType);
        Assert.Throws<DomainException>(() => branding.ChangeLogo("%PDF-1.7"u8.ToArray()));
        Assert.Throws<DomainException>(() => branding.ChangeLogo("<svg onload='x'/>"u8.ToArray()));
        Assert.Throws<DomainException>(() => branding.ChangeLogo([.. Png, .. new byte[Picture.MaxBytes]]));
        branding.ChangeLogo(null);
        Assert.Null(branding.Logo);
    }
}
