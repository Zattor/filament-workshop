using System.Net;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class PasswordResetTests
{
    private const string NewPassword = "ein-ganz-neues-passwort";
    private const string WrongCredentials = "E-Mail-Adresse oder Passwort stimmen nicht.";

    [Fact]
    public async Task The_operator_creates_a_reset_link_with_which_a_friend_sets_a_new_password()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);

        var page = await CreateResetLinkAsync(anna, "ben");

        Assert.Equal(
            "Der Rücksetzlink für ben ist erzeugt. Gib ihn weiter; er gilt 24 Stunden und nur einmal. Ein früherer Rücksetzlink für dieses Konto gilt nicht mehr.",
            page.Text("[data-reset-created] label"));
        var link = new Uri(page.Document.QuerySelector("[data-reset-link]")!.GetAttribute("value")!);
        Assert.StartsWith(TestInstance.PublicUrl + "/password-reset/", link.ToString());

        var done = await ResetPasswordAsync(instance.NewBrowser(), link.AbsolutePath, NewPassword);

        Assert.Equal("Dein Passwort ist neu gesetzt. Melde dich jetzt damit an.", done.Text("[role=status]"));
        var fresh = instance.NewBrowser();
        Assert.Equal(WrongCredentials, (await fresh.SignInAsync(TestUser.Ben)).Text("[role=alert]"));
        Assert.Equal("/inventory", (await fresh.SignInAsync(TestUser.Ben.Email, NewPassword)).Url.AbsolutePath);
    }

    [Fact]
    public async Task Setting_a_new_password_with_the_link_ends_every_session_of_the_account()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var phone = await instance.SignUpAsync(TestUser.Ben);
        var laptop = instance.NewBrowser();
        await laptop.SignInAsync(TestUser.Ben);
        var path = await ResetLinkPathAsync(anna, "ben");

        await ResetPasswordAsync(laptop, path, NewPassword);

        Assert.Equal("/login", (await phone.GetAsync("/inventory")).Url.AbsolutePath);
        Assert.Equal("/login", (await laptop.GetAsync("/more")).Url.AbsolutePath);
        Assert.Equal("Du bist als anna angemeldet und Betreiber dieser Instanz.", await anna.AccountLineAsync());
    }

    [Fact]
    public async Task A_link_works_only_once()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);
        var path = await ResetLinkPathAsync(anna, "ben");
        await ResetPasswordAsync(instance.NewBrowser(), path, NewPassword);

        var page = await instance.NewBrowser().GetAsync(path);

        Assert.Equal("Dieser Rücksetzlink wurde schon verwendet. Bitte den Betreiber um einen neuen.", page.Text("[data-reset-problem]"));
        Assert.Null(page.Document.QuerySelector("form[data-password-reset]"));
    }

    [Fact]
    public async Task A_link_is_valid_for_24_hours()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);
        var path = await ResetLinkPathAsync(anna, "ben");

        instance.Clock.Advance(TimeSpan.FromHours(24) - TimeSpan.FromMinutes(1));
        var ben = instance.NewBrowser();
        var form = await ben.GetAsync(path);
        Assert.NotNull(form.Document.QuerySelector("form[data-password-reset]"));

        instance.Clock.Advance(TimeSpan.FromMinutes(1));
        var page = await ben.SubmitFormAsync(form, "form[data-password-reset]", ("NewPassword", NewPassword));

        Assert.Equal("Dieser Rücksetzlink ist abgelaufen. Bitte den Betreiber um einen neuen.", page.Text("[data-reset-problem]"));
        Assert.Equal("/inventory", (await instance.NewBrowser().SignInAsync(TestUser.Ben)).Url.AbsolutePath);
    }

    [Fact]
    public async Task A_new_link_makes_the_earlier_one_of_the_same_account_invalid()
    {
        var carla = TestUser.Named("carla");
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);
        await instance.SignUpAsync(carla);
        var first = await ResetLinkPathAsync(anna, "ben");
        var carlas = await ResetLinkPathAsync(anna, "carla");
        var second = await ResetLinkPathAsync(anna, "ben");

        var page = await instance.NewBrowser().GetAsync(first);

        Assert.Equal("Diesen Rücksetzlink gibt es nicht oder nicht mehr. Bitte den Betreiber um einen neuen.", page.Text("[data-reset-problem]"));
        Assert.NotNull((await instance.NewBrowser().GetAsync(carlas)).Document.QuerySelector("form[data-password-reset]"));
        await ResetPasswordAsync(instance.NewBrowser(), second, NewPassword);
        Assert.Equal("/inventory", (await instance.NewBrowser().SignInAsync(TestUser.Ben.Email, NewPassword)).Url.AbsolutePath);
    }

    [Fact]
    public async Task A_link_that_never_existed_is_refused_with_a_german_message()
    {
        await using var instance = TestInstance.Start();

        var page = await instance.NewBrowser().GetAsync("/password-reset/gibt-es-nicht");

        Assert.Equal("Diesen Rücksetzlink gibt es nicht oder nicht mehr. Bitte den Betreiber um einen neuen.", page.Text("[data-reset-problem]"));
        Assert.Null(page.Document.QuerySelector("form[data-password-reset]"));
    }

    [Fact]
    public async Task A_too_short_password_is_refused_and_the_link_stays_usable()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var path = await ResetLinkPathAsync(anna, "ben");

        var page = await ResetPasswordAsync(instance.NewBrowser(), path, "zu-kurz");

        Assert.Equal("Das Passwort braucht mindestens 10 Zeichen.", page.Text("form[data-password-reset] [role=alert]"));
        Assert.Equal("Du bist als ben angemeldet.", await ben.AccountLineAsync());
        Assert.Equal("Dein Passwort ist neu gesetzt. Melde dich jetzt damit an.",
            (await ResetPasswordAsync(instance.NewBrowser(), path, NewPassword)).Text("[role=status]"));
    }

    [Fact]
    public async Task A_new_password_lifts_the_lock_after_too_many_failed_sign_ins()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);
        var guesser = instance.NewBrowser();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await guesser.SignInAsync(TestUser.Ben.Email, "geraten-" + attempt);
        }

        await ResetPasswordAsync(instance.NewBrowser(), await ResetLinkPathAsync(anna, "ben"), NewPassword);

        Assert.Equal("/inventory", (await instance.NewBrowser().SignInAsync(TestUser.Ben.Email, NewPassword)).Url.AbsolutePath);
    }

    [Fact]
    public async Task The_operator_gets_no_link_for_their_own_account_on_the_page()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);

        var rows = (await anna.GetAsync("/operator/accounts")).Document.QuerySelectorAll("[data-account-row]");

        Assert.Equal(
            [("anna", false), ("ben", true)],
            rows.Select(row => (row.QuerySelector("[data-user-name]")!.TextContent.Trim(), row.QuerySelector("button[name=ResetFor]") is not null)));
    }

    [Fact]
    public async Task Nobody_but_the_operator_can_create_a_reset_link()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await instance.SignUpAsync(TestUser.Named("carla"));
        var id = (await anna.GetAsync("/operator/accounts")).Document.QuerySelectorAll("[data-account-row]")
            .Single(row => row.QuerySelector("[data-user-name]")!.TextContent.Trim() == "carla")
            .QuerySelector("button[name=ResetFor]")!.GetAttribute("value")!;

        // Ben sends what the operator's form would send, with the token of his own session.
        var token = (await ben.GetAsync("/more")).Document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        var page = await ben.PostAsync("/operator/accounts", ("_handler", "reset-password"), ("__RequestVerificationToken", token), ("ResetFor", id));

        Assert.Equal(HttpStatusCode.NotFound, page.Status);
        Assert.Null(page.Document.QuerySelector("[data-reset-link]"));
    }

    internal static async Task<Page> CreateResetLinkAsync(Browser operatorBrowser, string userName)
    {
        var list = await operatorBrowser.GetAsync("/operator/accounts");
        var row = list.Document.QuerySelectorAll("[data-account-row]")
            .Single(row => row.QuerySelector("[data-user-name]")!.TextContent.Trim() == userName);
        var id = row.QuerySelector("button[name=ResetFor]")!.GetAttribute("value")!;
        return await operatorBrowser.SubmitFormAsync(list, "form[data-accounts]", ("ResetFor", id));
    }

    internal static async Task<string> ResetLinkPathAsync(Browser operatorBrowser, string userName)
    {
        var page = await CreateResetLinkAsync(operatorBrowser, userName);
        return new Uri(page.Document.QuerySelector("[data-reset-link]")!.GetAttribute("value")!).AbsolutePath;
    }

    internal static async Task<Page> ResetPasswordAsync(Browser browser, string path, string newPassword) =>
        await browser.SubmitFormAsync(await browser.GetAsync(path), "form[data-password-reset]", ("NewPassword", newPassword));
}
