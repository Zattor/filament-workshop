using System.Net;
using AngleSharp.Dom;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>
/// "Hinfällig": running requests end without anybody's doing once what they are for is out of reach,
/// and every side clears closed requests out of its own list.
/// </summary>
public class LapsedRequestTests
{
    [Fact]
    public async Task Deleting_a_filament_lapses_every_running_request_for_it_unread_for_the_requesters_only()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ColorName", "Galaxy Black"));
        await RequestAsync(anna, "ben");
        await RequestAsync(carla, "ben");
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "carla"), "form[data-answer]", ("Answer.Action", "accept"));
        await OpenIncomingAsync(ben, "anna");
        var reported = instance.Pushes.Events.Count;

        await DeleteOnlyFilamentAsync(ben);

        Assert.All(RequestRows(await ben.GetAsync("/requests"), "[data-to-you]"), row =>
        {
            Assert.Equal("hinfällig", Text(row, "[data-state]"));
            Assert.False(row.HasAttribute("data-unread"));
        });
        Assert.Null(UnreadCount(await ben.GetAsync("/requests")));
        foreach (var requester in new[] { anna, carla })
        {
            var list = await requester.GetAsync("/requests");
            Assert.Equal("1", UnreadCount(list));
            var row = Assert.Single(RequestRows(list, "[data-from-you]"));
            Assert.Equal("hinfällig", Text(row, "[data-state]"));
            Assert.True(row.HasAttribute("data-unread"));
        }

        // Pushed to each requester, naming nobody.
        var lapses = instance.Pushes.Events.Skip(reported).ToList();
        Assert.Equal(2, lapses.Count);
        Assert.All(lapses, lapse =>
        {
            Assert.Equal(RequestState.Lapsed, lapse.State);
            Assert.Null(lapse.UserName);
            Assert.Equal(("Prusament", "PETG", "Galaxy Black"), (lapse.Manufacturer, lapse.Material, lapse.ColorName));
        });
        Assert.Equal(
            new[] { await FriendIdAsync(ben, "anna"), await FriendIdAsync(ben, "carla") }.Order(),
            lapses.Select(lapse => lapse.RecipientId).Order());
    }

    [Fact]
    public async Task A_handed_over_request_lapses_too_when_its_filament_is_deleted_or_its_requester_taken_out()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"));
        foreach (var (filament, manufacturer) in new[] { (0, "eSun"), (1, "Prusament") })
        {
            await RequestAsync(anna, "ben", filament);
            var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna", manufacturer), "form[data-answer]", ("Answer.Action", "accept"));
            Assert.Equal("übergeben", (await ben.SubmitFormAsync(accepted, "form[data-hand-over]")).Text("[data-state]"));
        }

        var sheet = await ben.GetAsync("/" + Rows(await ben.GetAsync("/inventory")).First(row => row.TextContent.Contains("eSun", StringComparison.Ordinal)).GetAttribute("href"));
        await ben.SubmitFormAsync(await ben.GetAsync("/" + sheet.Document.QuerySelector("[data-sheet] a[data-delete]")!.GetAttribute("href")), "form[data-delete]");
        Assert.Equal("hinfällig", (await OpenIncomingAsync(ben, "anna", "eSun")).Text("[data-state]"));
        Assert.Equal("übergeben", (await OpenIncomingAsync(ben, "anna", "Prusament")).Text("[data-state]"));

        await SwitchAsync(ben, "anna");
        var lapsed = await OpenIncomingAsync(ben, "anna", "Prusament");
        Assert.Equal("hinfällig", lapsed.Text("[data-state]"));
        Assert.Null(lapsed.Document.QuerySelector("form[data-return]"));
        Assert.Equal("2", UnreadCount(await anna.GetAsync("/requests")));
    }

    [Fact]
    public async Task A_returned_request_can_be_deleted_from_ones_own_list()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        await RequestAsync(anna, "ben");
        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben), "form[data-answer]", ("Answer.Action", "accept"));
        var handedOver = await ben.SubmitFormAsync(accepted, "form[data-hand-over]");
        Assert.Null(handedOver.Document.QuerySelector("form[data-remove]"));

        var returned = await ben.SubmitFormAsync(handedOver, "form[data-return]", ("Return.Grams", "0"));
        Assert.Equal("zurückgegeben", returned.Text("[data-state]"));
        var removed = await ben.SubmitFormAsync(returned, "form[data-remove]");

        Assert.Empty(RequestRows(removed, "[data-to-you]"));
        Assert.Equal("zurückgegeben", Text(Assert.Single(RequestRows(await anna.GetAsync("/requests"), "[data-from-you]")), "[data-state]"));
    }

    [Fact]
    public async Task A_request_stays_readable_once_its_filament_is_deleted_and_shows_no_reason_and_no_buttons()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ColorName", "Galaxy Black"));
        var made = await RequestAsync(anna, "ben", ("Request.Grams", "200"), ("Request.Message", "Für ein Gehäuse"));

        await DeleteOnlyFilamentAsync(ben);

        foreach (var detail in new[] { await anna.GetAsync(made.Url.AbsolutePath), await OpenIncomingAsync(ben) })
        {
            Assert.Equal(HttpStatusCode.OK, detail.Status);
            Assert.Equal("hinfällig", detail.Text("[data-state]"));
            Assert.Equal("Prusament PETG", detail.Text("[data-filament-name]"));
            Assert.Equal("Galaxy Black", detail.Text("[data-color-name]"));
            Assert.Equal("200 g", detail.Text("[data-grams]"));
            Assert.Equal("Für ein Gehäuse", detail.Text("[data-message]"));
            Assert.Null(detail.Document.QuerySelector("form[data-withdraw], form[data-answer], form[data-decline], [data-own-remaining]"));
        }

        // The requester learns the state, and nothing of why.
        var main = (await anna.GetAsync(made.Url.AbsolutePath)).Document.QuerySelector("main")!.TextContent;
        foreach (var reason in new[] { "gelöscht", "verborgen", "Freigabe", "herausgenommen" })
        {
            Assert.DoesNotContain(reason, main, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Hiding_a_filament_lapses_its_running_requests_and_leaves_those_already_closed_as_they_are()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        var own = await AddSomeFilamentAsync(ben);
        await RequestAsync(anna, "ben");
        await carla.SubmitFormAsync(await RequestAsync(carla, "ben"), "form[data-withdraw]");
        await OpenIncomingAsync(ben, "anna");
        await OpenIncomingAsync(ben, "carla");
        var reported = instance.Pushes.Events.Count;

        var form = await ben.GetAsync("/" + Rows(own).Single().GetAttribute("href") + "/edit");
        await ben.SubmitFormAsync(form, "form", ("Input.Hidden", "true"));

        Assert.Equal("hinfällig", Text(Assert.Single(RequestRows(await anna.GetAsync("/requests"), "[data-from-you]")), "[data-state]"));
        Assert.Equal("1", UnreadCount(await anna.GetAsync("/requests")));
        Assert.Equal("zurückgezogen", Text(Assert.Single(RequestRows(await carla.GetAsync("/requests"), "[data-from-you]")), "[data-state]"));
        Assert.Null(UnreadCount(await carla.GetAsync("/requests")));
        Assert.Null(UnreadCount(await ben.GetAsync("/requests")));
        var lapse = Assert.Single(instance.Pushes.Events.Skip(reported));
        Assert.Equal((RequestState.Lapsed, (string?)null), (lapse.State, lapse.UserName));

        // Saving it again while it stays hidden changes nothing more.
        await ben.SubmitFormAsync(await ben.GetAsync("/" + Rows(own).Single().GetAttribute("href") + "/edit"), "form", ("Input.Note", "Für später"));
        Assert.Single(instance.Pushes.Events.Skip(reported));
    }

    [Fact]
    public async Task Taking_a_friend_out_of_the_sharing_lapses_their_running_requests_to_the_owner_and_no_others()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"));
        await AddSomeFilamentAsync(anna);
        await RequestAsync(anna, "ben", filament: 0);
        await RequestAsync(anna, "ben", filament: 1);
        await RequestAsync(carla, "ben", filament: 0);
        await RequestAsync(ben, "anna");
        foreach (var manufacturer in new[] { "Prusament", "eSun" })
        {
            await OpenIncomingAsync(ben, "anna", manufacturer);
        }

        await OpenIncomingAsync(ben, "carla");
        await OpenIncomingAsync(anna, "ben");
        await OpenOutgoingAsync(ben);
        var reported = instance.Pushes.Events.Count;

        await SwitchAsync(ben, "anna");

        var fromAnna = await anna.GetAsync("/requests");
        Assert.Equal(["hinfällig", "hinfällig"], RequestRows(fromAnna, "[data-from-you]").Select(row => Text(row, "[data-state]")));
        Assert.Equal("2", UnreadCount(fromAnna));

        // Carla's request to Ben and Ben's own request to Anna run on.
        Assert.Equal("offen", Text(Assert.Single(RequestRows(fromAnna, "[data-to-you]")), "[data-state]"));
        Assert.Equal("offen", Text(Assert.Single(RequestRows(await carla.GetAsync("/requests"), "[data-from-you]")), "[data-state]"));
        Assert.Null(UnreadCount(await ben.GetAsync("/requests")));
        var lapses = instance.Pushes.Events.Skip(reported).ToList();
        Assert.Equal(2, lapses.Count);
        Assert.All(lapses, lapse => Assert.Equal((RequestState.Lapsed, (string?)null), (lapse.State, lapse.UserName)));

        // Taken out, Anna can ask for nothing new.
        Assert.Empty(Rows(await OpenFriendAsync(anna, "ben")));
    }

    [Fact]
    public async Task A_filament_falling_to_nothing_without_being_deleted_leaves_its_requests_running()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var own = await AddSomeFilamentAsync(ben);
        await RequestAsync(anna, "ben");
        var reported = instance.Pushes.Events.Count;

        var sheet = await ben.GetAsync("/" + Rows(own).Single().GetAttribute("href"));
        var question = await ben.SubmitFormAsync(sheet, "form[data-set-remaining]", ("Remaining.Grams", "0"));
        Assert.Equal("Filament aufgebraucht, löschen?", question.Text("[data-sheet] [data-question]"));

        Assert.Equal("offen", Text(Assert.Single(RequestRows(await anna.GetAsync("/requests"), "[data-from-you]")), "[data-state]"));
        Assert.Equal(reported, instance.Pushes.Events.Count);
    }

    [Fact]
    public async Task Only_a_closed_request_can_be_deleted_from_ones_own_list_and_the_other_side_still_sees_it()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");
        Assert.Null(made.Document.QuerySelector("form[data-remove]"));

        var withdrawn = await anna.SubmitFormAsync(made, "form[data-withdraw]");
        Assert.Equal("Aus meiner Liste löschen", withdrawn.Text("form[data-remove] button"));
        var reported = instance.Pushes.Events.Count;

        var removed = await anna.SubmitFormAsync(withdrawn, "form[data-remove]");

        Assert.Equal("/requests", removed.Url.AbsolutePath);
        Assert.Empty(RequestRows(removed, "[data-from-you]"));
        Assert.Equal(HttpStatusCode.NotFound, (await anna.GetAsync(made.Url.AbsolutePath)).Status);

        // Ben was not told and still has it, unread, until he deletes it from his own list too.
        Assert.Equal(reported, instance.Pushes.Events.Count);
        var toBen = await ben.GetAsync("/requests");
        Assert.Equal("1", UnreadCount(toBen));
        Assert.Equal("zurückgezogen", Text(Assert.Single(RequestRows(toBen, "[data-to-you]")), "[data-state]"));
        var bensRemoved = await ben.SubmitFormAsync(await OpenIncomingAsync(ben), "form[data-remove]");
        Assert.Empty(RequestRows(bensRemoved, "[data-to-you]"));

        // Asking again for the same filament makes a new request.
        Assert.Equal("offen", (await RequestAsync(anna, "ben")).Text("[data-state]"));
    }

    [Fact]
    public async Task Nothing_lapses_or_disappears_after_a_while()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"));
        await RequestAsync(anna, "ben", filament: 0);
        await anna.SubmitFormAsync(await RequestAsync(anna, "ben", filament: 1), "form[data-withdraw]");

        // Well past every deadline the instance knows; the two sign in again, as their sessions have run out.
        instance.Clock.Advance(TimeSpan.FromDays(3 * 365));
        await anna.SignInAsync(TestUser.Anna);
        await ben.SignInAsync(TestUser.Ben);

        Assert.Equal(["offen", "zurückgezogen"], RequestRows(await anna.GetAsync("/requests"), "[data-from-you]").Select(row => Text(row, "[data-state]")!).Order());
        Assert.Equal(["offen", "zurückgezogen"], RequestRows(await ben.GetAsync("/requests"), "[data-to-you]").Select(row => Text(row, "[data-state]")!).Order());
    }

    [Fact]
    public async Task A_running_request_cannot_be_deleted_from_a_list_even_by_a_form_sent_without_the_page_offering_it()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        await RequestAsync(anna, "ben");
        var incoming = await OpenIncomingAsync(ben);
        Assert.Null(incoming.Document.QuerySelector("form[data-remove]"));

        var refused = await PostAsync(ben, incoming, "remove");

        Assert.Equal(HttpStatusCode.Conflict, refused.Status);
        Assert.Equal("offen", Text(Assert.Single(RequestRows(await ben.GetAsync("/requests"), "[data-to-you]")), "[data-state]"));
    }

    private static async Task<Page> PostAsync(Browser browser, Page page, string form)
    {
        var token = page.Document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        return await browser.PostAsync(page.Url.AbsolutePath, ("_handler", form), ("__RequestVerificationToken", token));
    }

    private static async Task DeleteOnlyFilamentAsync(Browser owner)
    {
        var sheet = await owner.GetAsync("/" + Rows(await owner.GetAsync("/inventory")).Single().GetAttribute("href"));
        var question = await owner.GetAsync("/" + sheet.Document.QuerySelector("[data-sheet] a[data-delete]")!.GetAttribute("href"));
        await owner.SubmitFormAsync(question, "form[data-delete]");
    }

    private static async Task SwitchAsync(Browser browser, string userName)
    {
        var page = await browser.GetAsync("/sharing");
        var button = page.Document.QuerySelectorAll("[data-sharing-friend]")
            .Single(friend => Text(friend, "[data-user-name]") == userName)
            .QuerySelector("button[role=switch]")!;
        await browser.SubmitFormAsync(page, "form[data-sharing]", (button.GetAttribute("name")!, button.GetAttribute("value")!));
    }

    private static string? UnreadCount(Page page) => page.Text("nav[data-tabs] [data-unread-count]");

    private static async Task<Guid> FriendIdAsync(Browser browser, string userName) =>
        Guid.Parse((await FriendLinkAsync(browser, userName)).GetAttribute("href")!.Split('/').Last());

    private static async Task<IElement> FriendLinkAsync(Browser browser, string userName) =>
        (await browser.GetAsync("/circle")).Document.QuerySelectorAll("a[data-friend]")
            .Single(link => link.TextContent.Trim() == userName);

    private static async Task<Page> OpenFriendAsync(Browser browser, string userName) =>
        await browser.GetAsync("/" + (await FriendLinkAsync(browser, userName)).GetAttribute("href"));

    private static async Task<Page> RequestAsync(Browser browser, string owner, params (string Name, string Value)[] fields) =>
        await RequestAsync(browser, owner, 0, fields);

    private static async Task<Page> RequestAsync(Browser browser, string owner, int filament, params (string Name, string Value)[] fields)
    {
        var sheet = await browser.GetAsync("/" + Rows(await OpenFriendAsync(browser, owner))[filament].GetAttribute("href"));
        return await browser.SubmitFormAsync(sheet, "form[data-request]", fields);
    }

    private static async Task<Page> OpenIncomingAsync(Browser browser, string from = "anna", string? manufacturer = null)
    {
        var row = RequestRows(await browser.GetAsync("/requests"), "[data-to-you]")
            .First(row => Text(row, "[data-other]") == from
                && (manufacturer is null || Text(row, "[data-filament-name]")!.StartsWith(manufacturer + " ", StringComparison.Ordinal)));
        return await browser.GetAsync("/" + row.GetAttribute("href"));
    }

    private static async Task<Page> OpenOutgoingAsync(Browser browser)
    {
        var row = RequestRows(await browser.GetAsync("/requests"), "[data-from-you]").First();
        return await browser.GetAsync("/" + row.GetAttribute("href"));
    }

    private static IElement[] Rows(Page page) => [.. page.Document.QuerySelectorAll("[data-filament]")];

    private static IElement[] RequestRows(Page page, string section) =>
        [.. page.Document.QuerySelectorAll(section).SelectMany(found => found.QuerySelectorAll("[data-request]"))];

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
