using System.Net;
using System.Text.RegularExpressions;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>The commands the operator runs in the container, through the application's own entry point.</summary>
public partial class OperatorCommandTests
{
    [Fact]
    public async Task A_command_prints_a_reset_link_with_which_the_operator_sets_a_new_password()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();

        var result = await instance.RunCommandForOutputAsync("reset-operator-password");

        Assert.Equal(0, result.ExitCode);
        var link = ResetLink().Match(result.Output);
        Assert.True(link.Success, result.Output);
        Assert.Contains("anna", result.Output);
        Assert.Contains("24 hours", result.Output);
        Assert.DoesNotContain(TestUser.Anna.Email, result.Output);

        await PasswordResetTests.ResetPasswordAsync(instance.NewBrowser(), new Uri(link.Value).AbsolutePath, "ein-neues-passwort");

        Assert.Equal("/login", (await anna.GetAsync("/inventory")).Url.AbsolutePath);
        Assert.Equal("/inventory", (await instance.NewBrowser().SignInAsync(TestUser.Anna.Email, "ein-neues-passwort")).Url.AbsolutePath);
    }

    [Fact]
    public async Task Before_there_is_an_operator_the_command_prints_no_link_and_fails()
    {
        await using var instance = TestInstance.Start();

        var result = await instance.RunCommandForOutputAsync("reset-operator-password");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("There is no operator yet", result.Output);
        Assert.DoesNotMatch(ResetLink(), result.Output);
    }

    [Fact]
    public async Task A_command_hands_the_operator_role_to_another_user()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var result = await instance.RunCommandForOutputAsync("transfer-operator", "Ben");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("ben is now the operator", result.Output);
        Assert.Equal("Du bist als ben angemeldet und Betreiber dieser Instanz.", await ben.AccountLineAsync());
        Assert.Equal("Du bist als anna angemeldet.", await anna.AccountLineAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await anna.GetAsync("/operator/accounts")).Status);
        var accounts = await ben.GetAsync("/operator/accounts");
        Assert.Equal(
            ["ben"],
            accounts.Document.QuerySelectorAll("[data-account-row]")
                .Where(row => row.QuerySelector("[data-operator]") is not null)
                .Select(row => row.QuerySelector("[data-user-name]")!.TextContent.Trim()));
    }

    [Fact]
    public async Task Handing_the_role_to_an_unknown_user_changes_nothing()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();

        var result = await instance.RunCommandForOutputAsync("transfer-operator", "niemand");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("There is no account with the user name 'niemand'.", result.Output);
        Assert.Equal("Du bist als anna angemeldet und Betreiber dieser Instanz.", await anna.AccountLineAsync());
    }

    [Fact]
    public async Task Handing_the_role_to_the_operator_changes_nothing()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();

        var result = await instance.RunCommandForOutputAsync("transfer-operator", "anna");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("anna is the operator already.", result.Output);
        Assert.Equal("Du bist als anna angemeldet und Betreiber dieser Instanz.", await anna.AccountLineAsync());
    }

    [Theory]
    [InlineData("transfer-operator")]
    [InlineData("transfer-operator", "ben", "anna")]
    [InlineData("do-something")]
    public async Task A_wrong_command_prints_the_usage_and_fails(params string[] arguments)
    {
        await using var instance = TestInstance.Start();

        var result = await instance.RunCommandForOutputAsync(arguments);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Usage:", result.Output);
        Assert.Contains("reset-operator-password", result.Output);
        Assert.Contains("transfer-operator <user name>", result.Output);
        Assert.Contains("backup", result.Output);
    }

    [GeneratedRegex(@"https://filament\.example/password-reset/\S+")]
    private static partial Regex ResetLink();
}
