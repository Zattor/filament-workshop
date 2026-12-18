using System.Net;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class OperatorPagesTests
{
    private static readonly TestUser Carla = TestUser.Named("carla");

    [Fact]
    public async Task The_operator_sees_all_accounts_with_user_name_and_e_mail_address()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(Carla);
        await instance.SignUpAsync(TestUser.Ben);

        var page = await anna.GetAsync("/operator/accounts");

        Assert.Equal("Konten", page.Text("h1"));
        Assert.Equal(
            [("anna", "anna@example.org", "Betreiber"), ("ben", "ben@example.org", null), ("carla", "carla@example.org", null)],
            page.Document.QuerySelectorAll("[data-account-row]").Select(row => (
                row.QuerySelector("[data-user-name]")!.TextContent.Trim(),
                row.QuerySelector("[data-email]")!.TextContent.Trim(),
                row.QuerySelector("[data-operator]")?.TextContent.Trim())));
    }

    [Theory]
    [InlineData("/operator/invitations")]
    [InlineData("/operator/accounts")]
    public async Task The_operator_pages_do_not_exist_for_anyone_else(string path)
    {
        await using var instance = TestInstance.Start();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var page = await ben.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, page.Status);
        Assert.Equal("Seite nicht gefunden", page.Text("h1"));
        Assert.DoesNotContain("@", page.Document.Body!.TextContent);
        Assert.Equal("/login", (await instance.NewBrowser().GetAsync(path)).Url.AbsolutePath);
    }

    [Fact]
    public async Task Nobody_but_the_operator_can_issue_or_revoke_an_invitation()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var path = await instance.IssueInvitationAsync();
        var list = await anna.GetAsync("/operator/invitations");
        var id = list.Document.QuerySelector("button[name=Revoke]")!.GetAttribute("value")!;

        // Ben sends what the operator's forms would send, with the tokens of his own session.
        var own = await ben.GetAsync("/more");
        var token = own.Document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        var issued = await ben.PostAsync("/operator/invitations", ("_handler", "issue-invitation"), ("__RequestVerificationToken", token));
        var revoked = await ben.PostAsync("/operator/invitations", ("_handler", "revoke-invitation"), ("__RequestVerificationToken", token), ("Revoke", id));

        Assert.Equal(HttpStatusCode.NotFound, issued.Status);
        Assert.Null(issued.Document.QuerySelector("[data-invitation-link]"));
        Assert.Equal(HttpStatusCode.NotFound, revoked.Status);
        Assert.Single((await anna.GetAsync("/operator/invitations")).Document.QuerySelectorAll("[data-invitation]"));
        Assert.NotNull((await instance.NewBrowser().GetAsync(path)).Document.QuerySelector("form"));
    }

    [Fact]
    public async Task Whoever_redeems_an_invitation_of_the_operator_has_an_ordinary_account_in_the_circle()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();

        var ben = await instance.SignUpAsync(TestUser.Ben);

        Assert.Equal("Du bist als ben angemeldet.", await ben.AccountLineAsync());
        Assert.Equal("/inventory", (await ben.GetAsync("/")).Url.AbsolutePath);
        Assert.Contains(
            (await anna.GetAsync("/operator/accounts")).Document.QuerySelectorAll("[data-user-name]"),
            name => name.TextContent.Trim() == "ben");
    }

    [Fact]
    public async Task Only_the_operator_finds_the_operator_pages_under_Mehr()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var links = (await anna.GetAsync("/more")).Document.QuerySelectorAll("[data-operator-pages] a");

        Assert.Equal(
            [("Einladungen", "operator/invitations"), ("Konten", "operator/accounts")],
            links.Select(link => (link.TextContent.Trim(), link.GetAttribute("href"))));
        Assert.Null((await ben.GetAsync("/more")).Document.QuerySelector("[data-operator-pages]"));
    }

    [Theory]
    [InlineData("/more")]
    [InlineData("/inventory")]
    [InlineData("/circle")]
    [InlineData("/requests")]
    public async Task Other_users_see_nobody_elses_e_mail_address(string path)
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        await instance.SignUpAsync(Carla);
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var html = (await ben.GetAsync(path)).Document.DocumentElement.OuterHtml;

        Assert.DoesNotContain(TestUser.Anna.Email, html);
        Assert.DoesNotContain(Carla.Email, html);
    }
}
