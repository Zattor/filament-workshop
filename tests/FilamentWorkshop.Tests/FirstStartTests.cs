using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class FirstStartTests
{
    [Fact]
    public async Task A_fresh_instance_logs_an_invitation_link_built_from_its_public_address()
    {
        await using var instance = TestInstance.Start();

        var line = Assert.Single(instance.Log.Lines, line => line.Contains("/invitation/"));
        Assert.Contains(TestInstance.PublicUrl + "/invitation/", line);

        var page = await instance.NewBrowser().GetAsync(instance.FirstInvitationPath());
        Assert.NotNull(page.Document.QuerySelector("form input[name='Input.Email']"));
        Assert.NotNull(page.Document.QuerySelector("form input[name='Input.UserName']"));
        Assert.NotNull(page.Document.QuerySelector("form input[name='Input.Password']"));
    }

    [Fact]
    public async Task Whoever_redeems_the_first_invitation_is_signed_in_as_the_operator()
    {
        await using var instance = TestInstance.Start();
        var browser = instance.NewBrowser();

        var page = await browser.RedeemInvitationAsync(instance.FirstInvitationPath(), TestUser.Anna);

        Assert.Equal("/inventory", page.Url.AbsolutePath);
        Assert.Contains("anna", await browser.AccountLineAsync());
        Assert.Contains("Betreiber", await browser.AccountLineAsync());
    }

    [Fact]
    public async Task A_friend_who_joins_later_is_not_the_operator()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();

        var ben = await instance.SignUpAsync(TestUser.Ben);

        Assert.Contains("ben", await ben.AccountLineAsync());
        Assert.DoesNotContain("Betreiber", await ben.AccountLineAsync());
    }

    [Fact]
    public async Task Restarting_without_an_account_logs_a_new_link_and_only_that_one_is_valid()
    {
        await using var instance = TestInstance.Start();
        var firstPath = instance.FirstInvitationPath();

        await instance.RestartAsync();

        var secondPath = instance.FirstInvitationPath();
        Assert.NotEqual(firstPath, secondPath);
        var stale = await instance.NewBrowser().GetAsync(firstPath);
        Assert.Null(stale.Document.QuerySelector("form"));
        var browser = instance.NewBrowser();
        await browser.RedeemInvitationAsync(secondPath, TestUser.Anna);
        Assert.Contains("Betreiber", await browser.AccountLineAsync());
    }

    [Fact]
    public async Task Once_an_account_exists_a_restart_logs_no_invitation()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();

        await instance.RestartAsync();

        Assert.DoesNotContain(instance.Log.Lines, line => line.Contains("/invitation/"));
    }
}
