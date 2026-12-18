using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class OperatorInvitationTests
{
    private const string Gone = "Diese Einladung gibt es nicht oder nicht mehr. Bitte den Betreiber um eine neue.";

    [Fact]
    public async Task The_operator_issues_an_invitation_and_is_shown_the_link_to_pass_on()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();

        var page = await anna.SubmitFormAsync(await anna.GetAsync("/operator/invitations"), "form[data-issue]");

        var link = new Uri(page.Document.QuerySelector("[data-invitation-link]")!.GetAttribute("value")!);
        Assert.StartsWith(TestInstance.PublicUrl + "/invitation/", link.ToString());

        var ben = instance.NewBrowser();
        await ben.RedeemInvitationAsync(link.AbsolutePath, TestUser.Ben);
        Assert.Equal("Du bist als ben angemeldet.", await ben.AccountLineAsync());
    }

    [Fact]
    public async Task The_operator_sees_the_open_invitations_with_the_day_they_expire()
    {
        await using var instance = TestInstance.Start(new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero));
        var anna = await instance.SignInOperatorAsync();
        Assert.Equal("Es gibt keine offene Einladung.", (await anna.GetAsync("/operator/invitations")).Text("[data-no-invitations]"));

        await instance.IssueInvitationAsync();
        instance.Clock.Advance(TimeSpan.FromDays(1));
        await instance.IssueInvitationAsync();

        var page = await anna.GetAsync("/operator/invitations");

        Assert.Equal(
            ["Gültig bis 22. Juni 2026, 12:00 Uhr", "Gültig bis 23. Juni 2026, 12:00 Uhr"],
            page.Document.QuerySelectorAll("[data-invitation] [data-expires]").Select(expires => expires.TextContent.Trim()));
    }

    [Fact]
    public async Task Redeemed_and_expired_invitations_are_no_longer_open()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);
        Assert.Empty((await anna.GetAsync("/operator/invitations")).Document.QuerySelectorAll("[data-invitation]"));

        await instance.IssueInvitationAsync();
        instance.Clock.Advance(TimeSpan.FromDays(7));

        Assert.Empty((await anna.GetAsync("/operator/invitations")).Document.QuerySelectorAll("[data-invitation]"));
    }

    [Fact]
    public async Task A_revoked_invitation_is_gone_from_the_list_and_cannot_be_redeemed()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var revoked = await instance.IssueInvitationAsync();
        instance.Clock.Advance(TimeSpan.FromHours(1));
        var kept = await instance.IssueInvitationAsync();
        var list = await anna.GetAsync("/operator/invitations");
        var first = list.Document.QuerySelector("[data-invitation] button[name=Revoke]")!.GetAttribute("value")!;

        var page = await anna.SubmitFormAsync(list, "form[data-invitations]", ("Revoke", first));

        Assert.Equal("Die Einladung ist widerrufen.", page.Text("[data-revoked]"));
        Assert.Single(page.Document.QuerySelectorAll("[data-invitation]"));

        var ben = instance.NewBrowser();
        var refused = await ben.GetAsync(revoked);
        Assert.Null(refused.Document.QuerySelector("form"));
        Assert.Equal(Gone, refused.Text("[data-invitation-problem]"));

        await ben.RedeemInvitationAsync(kept, TestUser.Ben);
        Assert.Contains("ben", await ben.AccountLineAsync());
    }

    [Fact]
    public async Task An_invitation_revoked_while_the_form_is_open_creates_no_account()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var path = await instance.IssueInvitationAsync();
        var ben = instance.NewBrowser();
        var form = await ben.GetAsync(path);
        var list = await anna.GetAsync("/operator/invitations");
        await anna.SubmitFormAsync(list, "form[data-invitations]",
            ("Revoke", list.Document.QuerySelector("button[name=Revoke]")!.GetAttribute("value")!));

        var page = await ben.SubmitFormAsync(form, "form",
            ("Input.Email", TestUser.Ben.Email), ("Input.UserName", TestUser.Ben.UserName), ("Input.Password", TestUser.Ben.Password));

        Assert.Equal(Gone, page.Text("[data-invitation-problem]"));
        Assert.Equal("/login", (await ben.GetAsync("/inventory")).Url.AbsolutePath);
    }

    [Fact]
    public async Task Revoking_an_invitation_that_was_redeemed_meanwhile_changes_nothing()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var path = await instance.IssueInvitationAsync();
        var list = await anna.GetAsync("/operator/invitations");
        var ben = instance.NewBrowser();
        await ben.RedeemInvitationAsync(path, TestUser.Ben);

        var page = await anna.SubmitFormAsync(list, "form[data-invitations]",
            ("Revoke", list.Document.QuerySelector("button[name=Revoke]")!.GetAttribute("value")!));

        Assert.Equal("Diese Einladung war nicht mehr offen.", page.Text("[data-not-revoked]"));
        Assert.Contains("ben", await ben.AccountLineAsync());
    }
}
