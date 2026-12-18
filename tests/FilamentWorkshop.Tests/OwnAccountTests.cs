using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class OwnAccountTests
{
    private const string WrongPassword = "Das aktuelle Passwort stimmt nicht.";
    private const string WrongCredentials = "E-Mail-Adresse oder Passwort stimmen nicht.";

    [Fact]
    public async Task The_own_account_is_found_under_Mehr_and_shows_user_name_and_e_mail_address()
    {
        await using var instance = TestInstance.Start();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var more = await ben.GetAsync("/more");
        var page = await ben.GetAsync("/" + more.Document.QuerySelector("a[data-own-account]")!.GetAttribute("href"));

        Assert.Equal("Konto", page.Text("h1"));
        Assert.Equal("more", page.Document.QuerySelector("a[data-back]")!.GetAttribute("href"));
        Assert.Equal("ben", page.Document.QuerySelector("input[name=UserName]")!.GetAttribute("value"));
        Assert.Equal("ben@example.org", page.Document.QuerySelector("input[name=Email]")!.GetAttribute("value"));
    }

    [Fact]
    public async Task A_user_changes_their_user_name_and_every_device_and_friend_sees_the_new_one()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var phone = await instance.SignUpAsync(TestUser.Ben);
        var laptop = instance.NewBrowser();
        await laptop.SignInAsync(TestUser.Ben);

        var page = await phone.SubmitFormAsync(await phone.GetAsync("/account"), "form[data-user-name]", ("UserName", "  Benedikt "));

        Assert.Equal("Dein Nutzername ist geändert.", page.Text("[role=status]"));
        Assert.Equal("Benedikt", page.Document.QuerySelector("input[name=UserName]")!.GetAttribute("value"));
        Assert.Equal("Du bist als Benedikt angemeldet.", await phone.AccountLineAsync());
        Assert.Equal("Du bist als Benedikt angemeldet.", await laptop.AccountLineAsync());
        Assert.Equal(
            ["anna", "Benedikt"],
            (await anna.GetAsync("/operator/accounts")).Document.QuerySelectorAll("[data-user-name]").Select(name => name.TextContent.Trim()));
    }

    [Theory]
    [InlineData("Anna", "Diesen Nutzernamen hat schon jemand.")]
    [InlineData("  ", "Diesen Nutzernamen kannst du nicht verwenden.")]
    [InlineData("ein-nutzername-mit-mehr-als-dreissig-zeichen", "Diesen Nutzernamen kannst du nicht verwenden.")]
    public async Task The_user_name_stays_unique_and_within_the_rules(string userName, string message)
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var page = await ben.SubmitFormAsync(await ben.GetAsync("/account"), "form[data-user-name]", ("UserName", userName));

        Assert.Equal(message, page.Text("form[data-user-name] [role=alert]"));
        Assert.Null(page.Document.QuerySelector("[role=status]"));
        Assert.Equal("Du bist als ben angemeldet.", await ben.AccountLineAsync());
    }

    [Fact]
    public async Task A_user_may_change_only_the_case_of_their_own_user_name()
    {
        await using var instance = TestInstance.Start();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        await ben.SubmitFormAsync(await ben.GetAsync("/account"), "form[data-user-name]", ("UserName", "Ben"));

        Assert.Equal("Du bist als Ben angemeldet.", await ben.AccountLineAsync());
    }

    [Fact]
    public async Task The_e_mail_address_changes_with_the_current_password()
    {
        await using var instance = TestInstance.Start();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var laptop = instance.NewBrowser();
        await laptop.SignInAsync(TestUser.Ben);

        var page = await ben.SubmitFormAsync(await ben.GetAsync("/account"), "form[data-email]",
            ("Email", "benedikt@example.org"), ("EmailPassword", TestUser.Ben.Password));

        Assert.Equal("Deine E-Mail-Adresse ist geändert.", page.Text("[role=status]"));
        Assert.Equal("benedikt@example.org", page.Document.QuerySelector("input[name=Email]")!.GetAttribute("value"));
        Assert.Equal("Du bist als ben angemeldet.", await laptop.AccountLineAsync());

        var fresh = instance.NewBrowser();
        Assert.Equal(WrongCredentials, (await fresh.SignInAsync(TestUser.Ben)).Text("[role=alert]"));
        Assert.Equal("/inventory", (await fresh.SignInAsync("benedikt@example.org", TestUser.Ben.Password)).Url.AbsolutePath);
    }

    [Theory]
    [InlineData("nicht-das-passwort")]
    [InlineData("")]
    public async Task Without_the_current_password_the_e_mail_address_stays(string password)
    {
        await using var instance = TestInstance.Start();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var page = await ben.SubmitFormAsync(await ben.GetAsync("/account"), "form[data-email]",
            ("Email", "benedikt@example.org"), ("EmailPassword", password));

        Assert.Equal(WrongPassword, page.Text("form[data-email] [role=alert]"));
        Assert.Null(page.Document.QuerySelector("[role=status]"));
        Assert.Equal("ben@example.org", (await ben.GetAsync("/account")).Document.QuerySelector("input[name=Email]")!.GetAttribute("value"));
        Assert.Equal("/inventory", (await instance.NewBrowser().SignInAsync(TestUser.Ben)).Url.AbsolutePath);
    }

    [Theory]
    [InlineData("ANNA@example.org", "Mit dieser E-Mail-Adresse gibt es schon ein Konto.")]
    [InlineData("keine-adresse", "Das ist keine gültige E-Mail-Adresse.")]
    [InlineData("", "Das ist keine gültige E-Mail-Adresse.")]
    public async Task The_e_mail_address_stays_unique_and_valid(string email, string message)
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var page = await ben.SubmitFormAsync(await ben.GetAsync("/account"), "form[data-email]",
            ("Email", email), ("EmailPassword", TestUser.Ben.Password));

        Assert.Equal(message, page.Text("form[data-email] [role=alert]"));
        Assert.Equal("/inventory", (await instance.NewBrowser().SignInAsync(TestUser.Ben)).Url.AbsolutePath);
        Assert.Equal("/inventory", (await instance.NewBrowser().SignInAsync(TestUser.Anna)).Url.AbsolutePath);
    }

    [Fact]
    public async Task After_a_password_change_every_other_session_has_ended_and_the_current_one_stays()
    {
        await using var instance = TestInstance.Start();
        var phone = await instance.SignUpAsync(TestUser.Ben);
        var laptop = instance.NewBrowser();
        await laptop.SignInAsync(TestUser.Ben);
        var tablet = instance.NewBrowser();
        await tablet.SignInAsync(TestUser.Ben);

        var page = await ChangePassword(phone, TestUser.Ben.Password, "ein-neues-passwort");

        Assert.Equal("Dein Passwort ist geändert. Auf allen anderen Geräten bist du jetzt abgemeldet.", page.Text("[role=status]"));
        Assert.Equal("/login", (await laptop.GetAsync("/inventory")).Url.AbsolutePath);
        Assert.Equal("/login", (await tablet.GetAsync("/more")).Url.AbsolutePath);
        Assert.Equal("Du bist als ben angemeldet.", await phone.AccountLineAsync());

        // The current session is as lasting as before: it survives a restart and weeks without use.
        await instance.RestartAsync();
        instance.Clock.Advance(TimeSpan.FromDays(80));
        Assert.Equal("/inventory", (await phone.GetAsync("/")).Url.AbsolutePath);
    }

    [Fact]
    public async Task After_a_password_change_only_the_new_password_signs_in()
    {
        await using var instance = TestInstance.Start();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        await ChangePassword(ben, TestUser.Ben.Password, "ein-neues-passwort");

        var fresh = instance.NewBrowser();
        Assert.Equal(WrongCredentials, (await fresh.SignInAsync(TestUser.Ben)).Text("[role=alert]"));
        Assert.Equal("/inventory", (await fresh.SignInAsync(TestUser.Ben.Email, "ein-neues-passwort")).Url.AbsolutePath);
    }

    [Theory]
    [InlineData("nicht-das-passwort")]
    [InlineData("")]
    public async Task Without_the_current_password_the_password_stays_and_no_session_ends(string current)
    {
        await using var instance = TestInstance.Start();
        var phone = await instance.SignUpAsync(TestUser.Ben);
        var laptop = instance.NewBrowser();
        await laptop.SignInAsync(TestUser.Ben);

        var page = await ChangePassword(phone, current, "ein-neues-passwort");

        Assert.Equal(WrongPassword, page.Text("form[data-password] [role=alert]"));
        Assert.Null(page.Document.QuerySelector("[role=status]"));
        Assert.Equal("Du bist als ben angemeldet.", await laptop.AccountLineAsync());
        Assert.Equal("/inventory", (await instance.NewBrowser().SignInAsync(TestUser.Ben)).Url.AbsolutePath);
    }

    [Fact]
    public async Task Guessing_the_current_password_on_the_account_page_is_slowed_down_like_signing_in()
    {
        const string lockedOut = "Zu viele Fehlversuche. Versuch es in ein paar Minuten noch einmal.";
        await using var instance = TestInstance.Start();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            Assert.Equal(WrongPassword, (await ChangePassword(ben, "geraten-" + attempt, "ein-neues-passwort")).Text("form[data-password] [role=alert]"));
            Assert.Equal(WrongPassword, (await ChangeEmail(ben, "b@example.org", "geraten-" + attempt)).Text("form[data-email] [role=alert]"));
        }

        Assert.Equal(lockedOut, (await ChangePassword(ben, "geraten-5", "ein-neues-passwort")).Text("form[data-password] [role=alert]"));
        Assert.Equal(lockedOut, (await ChangePassword(ben, TestUser.Ben.Password, "ein-neues-passwort")).Text("form[data-password] [role=alert]"));
        Assert.Equal(lockedOut, (await ChangeEmail(ben, "b@example.org", TestUser.Ben.Password)).Text("form[data-email] [role=alert]"));

        instance.Clock.Advance(TimeSpan.FromMinutes(6));

        Assert.Equal("Deine E-Mail-Adresse ist geändert.", (await ChangeEmail(ben, "b@example.org", TestUser.Ben.Password)).Text("[role=status]"));
    }

    [Fact]
    public async Task A_new_password_needs_ten_characters_too()
    {
        await using var instance = TestInstance.Start();
        var phone = await instance.SignUpAsync(TestUser.Ben);
        var laptop = instance.NewBrowser();
        await laptop.SignInAsync(TestUser.Ben);

        var page = await ChangePassword(phone, TestUser.Ben.Password, "aaaaaaaaa");

        Assert.Equal("Das Passwort braucht mindestens 10 Zeichen.", page.Text("form[data-password] [role=alert]"));
        Assert.Equal("Du bist als ben angemeldet.", await laptop.AccountLineAsync());
        Assert.All(page.Document.QuerySelectorAll("input[type=password]"), input => Assert.Null(input.GetAttribute("value")));
    }

    [Fact]
    public async Task A_password_change_touches_nobody_elses_sessions()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        await ChangePassword(ben, TestUser.Ben.Password, "ein-neues-passwort");

        Assert.Contains("anna", await anna.AccountLineAsync());
    }

    [Fact]
    public async Task The_account_page_asks_for_a_sign_in()
    {
        await using var instance = TestInstance.Start();

        Assert.Equal("/login", (await instance.NewBrowser().GetAsync("/account")).Url.AbsolutePath);
    }

    private static async Task<Page> ChangeEmail(Browser browser, string email, string password) => await browser.SubmitFormAsync(
        await browser.GetAsync("/account"), "form[data-email]", ("Email", email), ("EmailPassword", password));

    private static async Task<Page> ChangePassword(Browser browser, string current, string @new) => await browser.SubmitFormAsync(
        await browser.GetAsync("/account"), "form[data-password]", ("CurrentPassword", current), ("NewPassword", @new));
}
