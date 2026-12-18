using AngleSharp.Dom;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>
/// "Ungelesen": each side of a request learns that the other side moved it on, until it opens it,
/// and every such change is reported for push delivery.
/// </summary>
public class UnreadTests
{
    [Fact]
    public async Task A_new_request_is_unread_for_the_owner_until_they_open_it_and_never_for_the_requester()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);

        var made = await RequestAsync(anna, "ben");

        Assert.Null(UnreadCount(made));
        var fromAnna = await anna.GetAsync("/requests");
        Assert.Null(UnreadCount(fromAnna));
        Assert.False(IsUnread(Assert.Single(RequestRows(fromAnna, "[data-from-you]"))));

        var toBen = await ben.GetAsync("/requests");
        Assert.Equal("1", UnreadCount(toBen));
        Assert.True(IsUnread(Assert.Single(RequestRows(toBen, "[data-to-you]"))));

        // Opening it is enough; the page that opens it already counts it as read.
        var opened = await ben.GetAsync("/" + RequestRows(toBen, "[data-to-you]").Single().GetAttribute("href"));
        Assert.Null(UnreadCount(opened));
        var afterwards = await ben.GetAsync("/requests");
        Assert.Null(UnreadCount(afterwards));
        Assert.False(IsUnread(Assert.Single(RequestRows(afterwards, "[data-to-you]"))));
    }

    [Fact]
    public async Task A_change_by_the_owner_is_unread_for_the_requester_and_not_for_the_owner()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");

        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben), "form[data-answer]", ("Answer.Action", "accept"));

        Assert.Null(UnreadCount(accepted));
        Assert.False(IsUnread(Assert.Single(RequestRows(await ben.GetAsync("/requests"), "[data-to-you]"))));
        var fromAnna = await anna.GetAsync("/requests");
        Assert.Equal("1", UnreadCount(fromAnna));
        Assert.True(IsUnread(Assert.Single(RequestRows(fromAnna, "[data-from-you]"))));

        Assert.Null(UnreadCount(await anna.GetAsync(made.Url.AbsolutePath)));
        Assert.Null(UnreadCount(await anna.GetAsync("/requests")));
    }

    [Fact]
    public async Task A_change_by_the_requester_is_unread_for_the_owner_again_after_they_had_read_it()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");
        await OpenIncomingAsync(ben);

        var withdrawn = await anna.SubmitFormAsync(made, "form[data-withdraw]");

        Assert.Null(UnreadCount(withdrawn));
        var toBen = await ben.GetAsync("/requests");
        Assert.Equal("1", UnreadCount(toBen));
        Assert.True(IsUnread(Assert.Single(RequestRows(toBen, "[data-to-you]"))));
    }

    [Fact]
    public async Task Two_changes_in_a_row_make_one_unread_request_and_the_tab_counts_requests_not_changes()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"));
        await RequestAsync(anna, "ben", filament: 0);
        await RequestAsync(anna, "ben", filament: 1);
        await RequestAsync(carla, "ben", filament: 0);

        // Three requests to Ben, all unread.
        Assert.Equal("3", UnreadCount(await ben.GetAsync("/requests")));

        // Ben accepts and then declines one of Anna's: two changes, one unread request for her.
        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna", "Prusament"), "form[data-answer]", ("Answer.Action", "accept"));
        await ben.SubmitFormAsync(accepted, "form[data-decline]");
        var fromAnna = await anna.GetAsync("/requests");
        Assert.Equal("1", UnreadCount(fromAnna));
        Assert.Equal([true, false], RequestRows(fromAnna, "[data-from-you]").Select(IsUnread).OrderDescending());
        Assert.Equal("abgelehnt", RequestRows(fromAnna, "[data-from-you]").Single(IsUnread).QuerySelector("[data-state]")!.TextContent.Trim());

        // Ben opened one of three.
        Assert.Equal("2", UnreadCount(await ben.GetAsync("/requests")));
    }

    [Fact]
    public async Task The_count_on_the_tab_shows_on_every_page_and_says_what_it_counts()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        await RequestAsync(anna, "ben");

        var inventory = await ben.GetAsync("/inventory");

        var tab = inventory.Document.QuerySelectorAll("nav[data-tabs] a").Single(link => link.GetAttribute("href") == "requests");
        Assert.Equal("1", tab.QuerySelector("[data-unread-count]")?.TextContent.Trim());
        Assert.Equal("1 ungelesene Anfrage", tab.QuerySelector("[data-unread-count]")?.GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Every_change_is_reported_for_push_to_the_other_side_with_user_name_and_filament_but_never_to_the_one_who_made_it()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ColorName", "Galaxy Black"));
        var annaId = await FriendIdAsync(ben, "anna");
        var benId = await FriendIdAsync(anna, "ben");

        var made = await RequestAsync(anna, "ben", ("Request.Grams", "200"), ("Request.Message", "Für ein Gehäuse"));
        var requestId = Guid.Parse(made.Url.AbsolutePath.Split('/').Last());
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben), "form[data-answer]", ("Answer.Action", "accept"), ("Answer.Reply", "Klar"));
        await anna.SubmitFormAsync(await anna.GetAsync(made.Url.AbsolutePath), "form[data-withdraw]");

        Assert.Equal(
            [
                new RequestEvent(benId, requestId, RequestState.Open, "anna", "Prusament", "PETG", "Galaxy Black"),
                new RequestEvent(annaId, requestId, RequestState.Accepted, "ben", "Prusament", "PETG", "Galaxy Black"),
                new RequestEvent(benId, requestId, RequestState.Withdrawn, "anna", "Prusament", "PETG", "Galaxy Black"),
            ],
            instance.Pushes.Events);
    }

    [Fact]
    public async Task Opening_a_request_or_a_refused_change_reports_nothing()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");
        var stale = await anna.GetAsync(made.Url.AbsolutePath);
        await anna.SubmitFormAsync(made, "form[data-withdraw]");
        var reported = instance.Pushes.Events.Count;

        await OpenIncomingAsync(ben);
        await anna.SubmitFormAsync(stale, "form[data-withdraw]");

        Assert.Equal(2, reported);
        Assert.Equal(reported, instance.Pushes.Events.Count);
    }

    private static string? UnreadCount(Page page) => page.Text("nav[data-tabs] [data-unread-count]");

    private static bool IsUnread(IElement row) => row.HasAttribute("data-unread");

    /// <summary>The account of a friend, as the address of their inventory names it.</summary>
    private static async Task<Guid> FriendIdAsync(Browser browser, string userName) =>
        Guid.Parse((await FriendLinkAsync(browser, userName)).GetAttribute("href")!.Split('/').Last());

    private static async Task<IElement> FriendLinkAsync(Browser browser, string userName) =>
        (await browser.GetAsync("/circle")).Document.QuerySelectorAll("a[data-friend]")
            .Single(link => link.TextContent.Trim() == userName);

    private static async Task<Page> RequestAsync(Browser browser, string owner, params (string Name, string Value)[] fields) =>
        await RequestAsync(browser, owner, 0, fields);

    private static async Task<Page> RequestAsync(Browser browser, string owner, int filament, params (string Name, string Value)[] fields)
    {
        var friend = await FriendLinkAsync(browser, owner);
        var inventory = await browser.GetAsync("/" + friend.GetAttribute("href"));
        var sheet = await browser.GetAsync("/" + inventory.Document.QuerySelectorAll("[data-filament]")[filament].GetAttribute("href"));
        return await browser.SubmitFormAsync(sheet, "form[data-request]", fields);
    }

    private static async Task<Page> OpenIncomingAsync(Browser browser, string from = "anna", string? manufacturer = null)
    {
        var row = RequestRows(await browser.GetAsync("/requests"), "[data-to-you]")
            .First(row => row.QuerySelector("[data-other]")!.TextContent.Trim() == from
                && (manufacturer is null || row.QuerySelector("[data-filament-name]")!.TextContent.Trim().StartsWith(manufacturer + " ", StringComparison.Ordinal)));
        return await browser.GetAsync("/" + row.GetAttribute("href"));
    }

    private static IElement[] RequestRows(Page page, string section) =>
        [.. page.Document.QuerySelectorAll(section).SelectMany(found => found.QuerySelectorAll("[data-request]"))];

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
