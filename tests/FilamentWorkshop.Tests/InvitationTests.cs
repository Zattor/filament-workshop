using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class InvitationTests
{
    [Fact]
    public async Task An_invitation_can_be_redeemed_until_seven_days_have_passed()
    {
        await using var instance = TestInstance.Start();
        instance.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromMinutes(1));

        var browser = instance.NewBrowser();
        await browser.RedeemInvitationAsync(instance.FirstInvitationPath(), TestUser.Anna);

        Assert.Contains("anna", await browser.AccountLineAsync());
    }

    [Fact]
    public async Task After_seven_days_an_invitation_has_expired()
    {
        await using var instance = TestInstance.Start();
        instance.Clock.Advance(TimeSpan.FromDays(7));

        var page = await instance.NewBrowser().GetAsync(instance.FirstInvitationPath());

        Assert.Null(page.Document.QuerySelector("form"));
        Assert.Equal("Diese Einladung ist abgelaufen. Bitte den Betreiber um eine neue.", page.Text("[data-invitation-problem]"));
    }

    [Fact]
    public async Task An_invitation_that_expires_while_the_form_is_open_creates_no_account()
    {
        await using var instance = TestInstance.Start();
        var browser = instance.NewBrowser();
        var form = await browser.GetAsync(instance.FirstInvitationPath());
        instance.Clock.Advance(TimeSpan.FromDays(7));

        var page = await Submit(browser, form, TestUser.Anna);

        Assert.Equal("Diese Einladung ist abgelaufen. Bitte den Betreiber um eine neue.", page.Text("[data-invitation-problem]"));
        Assert.Equal("E-Mail-Adresse oder Passwort stimmen nicht.", (await instance.NewBrowser().SignInAsync(TestUser.Anna)).Text("[role=alert]"));
    }

    [Fact]
    public async Task An_expired_invitation_says_so_even_if_the_submitted_details_are_incomplete()
    {
        await using var instance = TestInstance.Start();
        var browser = instance.NewBrowser();
        var form = await browser.GetAsync(instance.FirstInvitationPath());
        instance.Clock.Advance(TimeSpan.FromDays(7));

        var page = await Submit(browser, form, TestUser.Anna with { Password = "kurz" });

        Assert.Null(page.Document.QuerySelector("form"));
        Assert.Equal("Diese Einladung ist abgelaufen. Bitte den Betreiber um eine neue.", page.Text("[data-invitation-problem]"));
    }

    [Fact]
    public async Task A_redeemed_invitation_cannot_be_opened_again()
    {
        await using var instance = TestInstance.Start();
        var path = instance.FirstInvitationPath();
        await instance.NewBrowser().RedeemInvitationAsync(path, TestUser.Anna);

        var page = await instance.NewBrowser().GetAsync(path);

        Assert.Null(page.Document.QuerySelector("form"));
        Assert.Equal("Diese Einladung wurde schon eingelöst. Bitte den Betreiber um eine neue.", page.Text("[data-invitation-problem]"));
    }

    [Fact]
    public async Task An_invitation_creates_one_account_even_if_two_people_had_the_form_open()
    {
        await using var instance = TestInstance.Start();
        var path = instance.FirstInvitationPath();
        var late = instance.NewBrowser();
        var form = await late.GetAsync(path);
        await instance.NewBrowser().RedeemInvitationAsync(path, TestUser.Anna);

        var page = await Submit(late, form, TestUser.Ben);

        Assert.Equal("Diese Einladung wurde schon eingelöst. Bitte den Betreiber um eine neue.", page.Text("[data-invitation-problem]"));
        Assert.Equal("/login", (await late.GetAsync("/")).Url.AbsolutePath);
    }

    [Fact]
    public async Task An_invitation_nobody_issued_is_refused()
    {
        await using var instance = TestInstance.Start();

        var page = await instance.NewBrowser().GetAsync("/invitation/" + new string('0', 64));

        Assert.Null(page.Document.QuerySelector("form"));
        Assert.Equal("Diese Einladung gibt es nicht oder nicht mehr. Bitte den Betreiber um eine neue.", page.Text("[data-invitation-problem]"));
    }

    [Fact]
    public async Task A_password_needs_ten_characters_of_any_kind()
    {
        await using var instance = TestInstance.Start();
        var browser = instance.NewBrowser();
        var path = instance.FirstInvitationPath();

        var refused = await browser.RedeemInvitationAsync(path, TestUser.Anna with { Password = "aaaaaaaaa" });

        Assert.Equal("Das Passwort braucht mindestens 10 Zeichen.", refused.Text(".validation-message"));
        Assert.Equal(string.Empty, refused.Document.QuerySelector("input[type=password]")!.GetAttribute("value") ?? string.Empty);

        await browser.RedeemInvitationAsync(path, TestUser.Anna with { Password = "aaaaaaaaaa" });

        Assert.Contains("anna", await browser.AccountLineAsync());
    }

    [Fact]
    public async Task Missing_details_are_asked_for_in_German()
    {
        await using var instance = TestInstance.Start();

        var page = await instance.NewBrowser().RedeemInvitationAsync(
            instance.FirstInvitationPath(), new TestUser(UserName: "", Email: "anna", Password: ""));

        Assert.Equal(
            ["Das ist keine gültige E-Mail-Adresse.", "Gib einen Nutzernamen ein.", "Gib ein Passwort ein."],
            page.Document.QuerySelectorAll(".validation-message").Select(message => message.TextContent));
    }

    [Fact]
    public async Task The_e_mail_address_is_unique_on_the_instance_whatever_its_case()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();

        var page = await instance.NewBrowser().RedeemInvitationAsync(
            await instance.IssueInvitationAsync(), TestUser.Ben with { Email = "Anna@Example.org" });

        Assert.Equal("Mit dieser E-Mail-Adresse gibt es schon ein Konto.", page.Text("[role=alert]"));
    }

    [Fact]
    public async Task The_user_name_is_unique_on_the_instance_whatever_its_case()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var browser = instance.NewBrowser();
        var path = await instance.IssueInvitationAsync();

        var page = await browser.RedeemInvitationAsync(path, TestUser.Ben with { UserName = "Anna" });

        Assert.Equal("Diesen Nutzernamen hat schon jemand.", page.Text("[role=alert]"));

        // The refused attempt has not used up the invitation.
        await browser.RedeemInvitationAsync(path, TestUser.Ben);
        Assert.Contains("ben", await browser.AccountLineAsync());
    }

    [Fact]
    public async Task A_user_name_may_contain_umlauts_and_spaces()
    {
        await using var instance = TestInstance.Start();

        var browser = instance.NewBrowser();
        await browser.RedeemInvitationAsync(instance.FirstInvitationPath(), TestUser.Anna with { UserName = "Jörg Müller" });

        Assert.Contains("Jörg Müller", await browser.AccountLineAsync());
    }

    private static Task<Page> Submit(Browser browser, Page form, TestUser user) => browser.SubmitFormAsync(
        form, "form", ("Input.Email", user.Email), ("Input.UserName", user.UserName), ("Input.Password", user.Password));
}
