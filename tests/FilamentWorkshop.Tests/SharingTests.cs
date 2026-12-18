using System.Net;
using AngleSharp.Dom;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class SharingTests
{
    [Fact]
    public async Task The_sharing_lies_under_Mehr_and_lists_every_friend_with_a_switch_turned_on()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Named("carla"));
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var more = await ben.GetAsync("/more");
        var link = more.Document.QuerySelector("a[data-sharing]");
        Assert.Equal("Freigabe", link?.TextContent.Trim());
        var sharing = await ben.GetAsync("/" + link!.GetAttribute("href"));

        Assert.Equal(HttpStatusCode.OK, sharing.Status);
        Assert.Equal("Freigabe", sharing.Text("h1"));
        Assert.Equal("more", sharing.Document.QuerySelector("a[data-back]")?.GetAttribute("href"));
        Assert.Equal("Mehr", sharing.Text("nav[data-tabs] a[aria-current=page]"));
        Assert.Equal(
            "Wer herausgenommen ist, bekommt keinen Hinweis darauf und sieht deinen Bestand so, als hättest du nichts freigegeben.",
            sharing.Text("[data-no-notice]"));
        Assert.Equal(["anna", "carla"], Friends(sharing).Select(friend => Text(friend, "[data-user-name]")));
        Assert.All(Friends(sharing), friend => Assert.Equal("true", Switch(friend).GetAttribute("aria-checked")));
        Assert.All(Friends(sharing), friend => Assert.Equal(Text(friend, "[data-user-name]"), Switch(friend).GetAttribute("aria-label")));
    }

    [Fact]
    public async Task Someone_alone_in_the_circle_has_nobody_to_take_out()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();

        var sharing = await anna.GetAsync("/sharing");

        Assert.Empty(Friends(sharing));
        Assert.Equal("Außer dir ist noch niemand im Kreis.", sharing.Text("[data-empty]"));
    }

    [Fact]
    public async Task Someone_taken_out_sees_an_empty_inventory_like_that_of_a_user_who_shares_nothing()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));

        var sharing = await SwitchAsync(ben, "carla");

        var switched = Friends(sharing).Single(friend => Text(friend, "[data-user-name]") == "carla");
        Assert.Equal("false", Switch(switched).GetAttribute("aria-checked"));
        Assert.Equal("true", Switch(Friends(sharing).Single(friend => Text(friend, "[data-user-name]") == "anna")).GetAttribute("aria-checked"));

        Assert.Equal(["anna", "ben"], CircleNames(await carla.GetAsync("/circle")));
        var seen = await OpenFriendAsync(carla, "ben");
        Assert.Equal(HttpStatusCode.OK, seen.Status);
        Assert.Empty(Rows(seen));
        Assert.DoesNotContain("Prusament", seen.Document.Body!.TextContent);
        var nothingShared = await OpenFriendAsync(carla, "anna");
        Assert.Equal(
            nothingShared.Document.QuerySelector("main")!.InnerHtml.Replace("anna", "ben"),
            seen.Document.QuerySelector("main")!.InnerHtml);

        Assert.Equal(["Prusament"], Rows(await OpenFriendAsync(anna, "ben")).Select(row => Text(row, "[data-manufacturer]")));
    }

    [Fact]
    public async Task The_operator_taken_out_sees_nothing_either()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);

        await SwitchAsync(ben, "anna");

        Assert.Empty(Rows(await OpenFriendAsync(anna, "ben")));
    }

    [Fact]
    public async Task Taking_a_friend_out_leaves_the_own_view_of_their_inventory_as_it_was()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(carla, ("Input.Manufacturer", "eSun"));

        await SwitchAsync(ben, "carla");

        Assert.Equal(["eSun"], Rows(await OpenFriendAsync(ben, "carla")).Select(row => Text(row, "[data-manufacturer]")));
        var carlasSharing = await carla.GetAsync("/sharing");
        Assert.All(Friends(carlasSharing), friend => Assert.Equal("true", Switch(friend).GetAttribute("aria-checked")));
    }

    [Fact]
    public async Task A_friend_taken_back_in_sees_the_inventory_again()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        await SwitchAsync(ben, "carla");
        Assert.Empty(Rows(await OpenFriendAsync(carla, "ben")));

        var sharing = await SwitchAsync(ben, "carla");

        Assert.All(Friends(sharing), friend => Assert.Equal("true", Switch(friend).GetAttribute("aria-checked")));
        Assert.Equal(["Prusament"], Rows(await OpenFriendAsync(carla, "ben")).Select(row => Text(row, "[data-manufacturer]")));
    }

    [Fact]
    public async Task Switching_from_a_page_that_is_out_of_date_does_what_the_switch_showed()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben);
        var stale = await ben.GetAsync("/sharing");
        await SwitchAsync(ben, "carla");

        // The same page, open on a second device, still shows carla as shared with: switching there takes her out again, not back in.
        await ben.SubmitFormAsync(stale, "form[data-sharing]", SwitchField(stale, "carla"));

        Assert.Empty(Rows(await OpenFriendAsync(carla, "ben")));
    }

    [Fact]
    public async Task Someone_invited_later_is_shared_with_without_anyone_doing_anything()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        await SwitchAsync(ben, "anna");

        var dora = await instance.SignUpAsync(TestUser.Named("dora"));

        Assert.Equal(["Prusament"], Rows(await OpenFriendAsync(dora, "ben")).Select(row => Text(row, "[data-manufacturer]")));
        var sharing = await ben.GetAsync("/sharing");
        Assert.Equal("true", Switch(Friends(sharing).Single(friend => Text(friend, "[data-user-name]") == "dora")).GetAttribute("aria-checked"));
        Assert.Equal("false", Switch(Friends(sharing).Single(friend => Text(friend, "[data-user-name]") == "anna")).GetAttribute("aria-checked"));
    }

    [Fact]
    public async Task Nobody_outside_the_circle_can_be_taken_out()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var page = await ben.GetAsync("/sharing");

        var after = await ben.SubmitFormAsync(page, "form[data-sharing]", ("Exclude", Guid.NewGuid().ToString()));

        Assert.Equal(HttpStatusCode.OK, after.Status);
        Assert.Equal(["anna"], Friends(after).Select(friend => Text(friend, "[data-user-name]")));
        Assert.All(Friends(after), friend => Assert.Equal("true", Switch(friend).GetAttribute("aria-checked")));
    }

    [Fact]
    public async Task Nobody_reaches_the_sharing_without_being_signed_in()
    {
        await using var instance = TestInstance.Start();

        Assert.Equal("/login", (await instance.NewBrowser().GetAsync("/sharing")).Url.AbsolutePath);
    }

    private static async Task<Page> SwitchAsync(Browser browser, string userName)
    {
        var page = await browser.GetAsync("/sharing");
        return await browser.SubmitFormAsync(page, "form[data-sharing]", SwitchField(page, userName));
    }

    private static (string Name, string Value) SwitchField(Page page, string userName)
    {
        var button = Switch(Friends(page).Single(friend => Text(friend, "[data-user-name]") == userName));
        return (button.GetAttribute("name")!, button.GetAttribute("value")!);
    }

    private static async Task<Page> OpenFriendAsync(Browser browser, string userName)
    {
        var friend = (await browser.GetAsync("/circle")).Document.QuerySelectorAll("a[data-friend]")
            .Single(link => link.TextContent.Trim() == userName);
        return await browser.GetAsync("/" + friend.GetAttribute("href"));
    }

    private static IEnumerable<string> CircleNames(Page circle) =>
        circle.Document.QuerySelectorAll("a[data-friend]").Select(link => link.TextContent.Trim());

    private static IHtmlCollection<IElement> Friends(Page page) => page.Document.QuerySelectorAll("[data-sharing-friend]");

    private static IElement Switch(IElement friend) => friend.QuerySelector("button[role=switch]")
        ?? throw new InvalidOperationException("The friend has no switch.");

    private static IHtmlCollection<IElement> Rows(Page page) => page.Document.QuerySelectorAll("[data-filament]");

    private static string? Text(IElement element, string selector) => element.QuerySelector(selector)?.TextContent.Trim();

    private static async Task<Page> AddSomeFilamentAsync(Browser browser, params (string Name, string Value)[] fields) =>
        await browser.SubmitFormAsync(await browser.GetAsync("/inventory/new/details"), "form",
        [
            .. new[]
            {
                ("Input.Manufacturer", "Prusament"), ("Input.Material", "PLA"),
                ("Input.ColorName", "Schwarz"), ("Input.Color", "#1a1a1a"),
            }.Where(given => fields.All(field => field.Name != given.Item1)),
            .. fields,
        ]);
}
