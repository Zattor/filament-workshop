using System.Net;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class SignInTests
{
    private const string WrongCredentials = "E-Mail-Adresse oder Passwort stimmen nicht.";
    private const string LockedOut = "Zu viele Fehlversuche. Versuch es in ein paar Minuten noch einmal.";

    [Fact]
    public async Task Signing_out_ends_the_session_and_signing_in_starts_one()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var afterSignOut = await browser.SignOutAsync();

        Assert.Equal("/login", afterSignOut.Url.AbsolutePath);
        Assert.Equal("/login", (await browser.GetAsync("/")).Url.AbsolutePath);

        var afterSignIn = await browser.SignInAsync(TestUser.Anna);

        Assert.Equal("/", afterSignIn.Url.AbsolutePath);
        Assert.Contains("anna", afterSignIn.Text("[data-account]"));
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_e_mail_address_get_the_same_answer()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var browser = instance.NewBrowser();

        var wrongPassword = await browser.SignInAsync(TestUser.Anna.Email, "nicht-das-passwort");
        var unknownEmail = await browser.SignInAsync("niemand@example.org", TestUser.Anna.Password);

        Assert.Equal(WrongCredentials, wrongPassword.Text("[role=alert]"));
        Assert.Equal(WrongCredentials, unknownEmail.Text("[role=alert]"));
        Assert.Equal("/login", (await browser.GetAsync("/")).Url.AbsolutePath);
    }

    [Fact]
    public async Task Repeated_failed_attempts_lock_the_account_for_a_few_minutes()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var browser = instance.NewBrowser();
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Equal(WrongCredentials, (await browser.SignInAsync(TestUser.Anna.Email, "geraten-" + attempt)).Text("[role=alert]"));
        }

        Assert.Equal(LockedOut, (await browser.SignInAsync(TestUser.Anna.Email, "geraten-5")).Text("[role=alert]"));
        Assert.Equal(LockedOut, (await browser.SignInAsync(TestUser.Anna)).Text("[role=alert]"));

        instance.Clock.Advance(TimeSpan.FromMinutes(6));

        Assert.Equal("/", (await browser.SignInAsync(TestUser.Anna)).Url.AbsolutePath);
    }

    [Fact]
    public async Task One_account_can_be_signed_in_on_several_devices_at_once()
    {
        await using var instance = TestInstance.Start();
        var phone = await instance.SignInOperatorAsync();
        var laptop = await instance.SignInOperatorAsync();

        Assert.Contains("anna", (await phone.GetAsync("/")).Text("[data-account]"));
        Assert.Contains("anna", (await laptop.GetAsync("/")).Text("[data-account]"));

        await laptop.SignOutAsync();

        Assert.Contains("anna", (await phone.GetAsync("/")).Text("[data-account]"));
    }

    [Fact]
    public async Task A_session_lasts_as_long_as_the_device_is_used_every_ninety_days()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        for (var visit = 1; visit <= 3; visit++)
        {
            instance.Clock.Advance(TimeSpan.FromDays(80));
            Assert.Equal("/", (await browser.GetAsync("/")).Url.AbsolutePath);
        }
    }

    [Fact]
    public async Task A_session_ends_after_ninety_days_without_use()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        instance.Clock.Advance(TimeSpan.FromDays(91));

        Assert.Equal("/login", (await browser.GetAsync("/")).Url.AbsolutePath);
    }

    [Fact]
    public async Task A_session_survives_a_restart_of_the_instance()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        await instance.RestartAsync();

        Assert.Equal("/", (await browser.GetAsync("/")).Url.AbsolutePath);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/not-found")]
    [InlineData("/no-such-page")]
    public async Task Pages_ask_for_a_sign_in(string path)
    {
        await using var instance = TestInstance.Start();

        var page = await instance.NewBrowser().GetAsync(path);

        Assert.Equal("/login", page.Url.AbsolutePath);
        Assert.Equal("Anmelden", page.Text("h1"));
    }

    [Theory]
    [InlineData("/login")]
    [InlineData("/health")]
    [InlineData("/app.css")]
    public async Task Signing_in_and_what_it_needs_are_open_to_everyone(string path)
    {
        await using var instance = TestInstance.Start();

        var page = await instance.NewBrowser().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, page.Status);
        Assert.Equal(path, page.Url.AbsolutePath);
    }

    [Fact]
    public async Task After_signing_in_the_visitor_lands_on_the_page_they_asked_for()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var browser = instance.NewBrowser();
        var login = await browser.GetAsync("/health-of-my-filaments");

        var page = await browser.SignInAsync(TestUser.Anna.Email, TestUser.Anna.Password, login.Url.PathAndQuery);

        Assert.Equal("/health-of-my-filaments", page.Url.AbsolutePath);
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    public async Task Signing_in_never_leads_away_from_the_instance(string returnUrl)
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();

        var page = await instance.NewBrowser().SignInAsync(
            TestUser.Anna.Email, TestUser.Anna.Password, "/login?ReturnUrl=" + Uri.EscapeDataString(returnUrl));

        Assert.Equal("localhost", page.Url.Host);
        Assert.Equal("/", page.Url.AbsolutePath);
    }

    [Fact]
    public async Task The_log_holds_no_e_mail_addresses()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);
        await instance.NewBrowser().RedeemInvitationAsync(await instance.IssueInvitationAsync(), TestUser.Named("carla") with { Email = TestUser.Ben.Email });
        await browser.SignOutAsync();
        await browser.SignInAsync("niemand@example.org", "irgendein-passwort");
        for (var attempt = 1; attempt <= 6; attempt++)
        {
            await browser.SignInAsync(TestUser.Anna.Email, "geraten-" + attempt);
        }

        instance.Clock.Advance(TimeSpan.FromMinutes(6));
        await browser.SignInAsync(TestUser.Anna);

        Assert.DoesNotContain(instance.Log.Lines, line => line.Contains('@'));
    }
}
