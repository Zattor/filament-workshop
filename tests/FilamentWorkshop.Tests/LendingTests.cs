using System.Net;
using AngleSharp.Dom;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>
/// Verleihen: the owner hands a filament over for an accepted request, and enters what was used when it comes back.
/// </summary>
public class LendingTests
{
    private const string LentHint = "Das Filament ist gerade verliehen. Übergeben oder abgeben kannst du es erst, wenn es zurück ist.";

    [Fact]
    public async Task Handing_over_an_accepted_request_lends_the_filament_which_stays_in_the_owners_inventory()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");
        await AcceptAsync(ben, "anna");

        var handedOver = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna"), "form[data-hand-over]");

        Assert.Equal(HttpStatusCode.OK, handedOver.Status);
        Assert.Equal("übergeben", handedOver.Text("[data-state]"));
        var own = Assert.Single(Rows(await ben.GetAsync("/inventory")));
        Assert.Equal("verliehen an anna", Text(own, "[data-lent]"));
        Assert.Equal("1.000 g von 1.000 g", Text(own, "[data-amount]"));
        // Friends see only that it is lent, the requester as well as anybody else.
        Assert.Equal("verliehen", Text(Assert.Single(Rows(await OpenFriendAsync(anna, "ben"))), "[data-lent]"));
        Assert.Equal("verliehen", Text(Assert.Single(Rows(await OpenFriendAsync(carla, "ben"))), "[data-lent]"));
        var hit = Assert.Single((await carla.GetAsync("/circle?q=Prusament")).Document.QuerySelectorAll("[data-hit]"));
        Assert.Equal("verliehen", Text(hit, "[data-lent]"));

        Assert.Equal("übergeben", (await anna.GetAsync(made.Url.AbsolutePath)).Text("[data-state]"));
    }

    [Fact]
    public async Task An_accepted_request_offers_handing_over_and_other_states_do_not()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");

        Assert.Null((await OpenIncomingAsync(ben, "anna")).Document.QuerySelector("form[data-hand-over]"));
        var accepted = await AcceptAsync(ben, "anna");
        Assert.Equal("Übergeben", accepted.Text("form[data-hand-over] button"));
        Assert.Null(accepted.Document.QuerySelector("[data-lent-hint]"));
        Assert.Null((await anna.GetAsync(made.Url.AbsolutePath)).Document.QuerySelector("form[data-hand-over]"));
    }

    [Fact]
    public async Task A_lent_filament_stays_requestable_and_further_requests_can_be_accepted_but_not_handed_over()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben);
        await RequestAsync(anna, "ben");
        await RequestAsync(carla, "ben");
        await AcceptAsync(ben, "anna");
        await AcceptAsync(ben, "carla");
        // Carla's request as a tab left open from before Anna's was handed over.
        var staleForCarla = await OpenIncomingAsync(ben, "carla");
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna"), "form[data-hand-over]");

        var lent = await OpenIncomingAsync(ben, "carla");
        Assert.Equal("angenommen", lent.Text("[data-state]"));
        Assert.Null(lent.Document.QuerySelector("form[data-hand-over]"));
        Assert.Equal(LentHint, lent.Text("[data-lent-hint]"));
        Assert.NotNull(lent.Document.QuerySelector("form[data-decline]"));

        var second = await ben.SubmitFormAsync(staleForCarla, "form[data-hand-over]");
        Assert.Equal(HttpStatusCode.Conflict, second.Status);
        Assert.Equal(LentHint, second.Text("[data-refused]"));
        Assert.Equal("angenommen", (await OpenIncomingAsync(ben, "carla")).Text("[data-state]"));

        // Still visible and requestable for a further friend, whose request can be accepted too.
        var dora = await instance.SignUpAsync(TestUser.Named("dora"));
        Assert.Equal("offen", (await RequestAsync(dora, "ben")).Text("[data-state]"));
        Assert.Equal("angenommen", (await AcceptAsync(ben, "dora")).Text("[data-state]"));
    }

    [Fact]
    public async Task After_handing_over_the_request_can_be_neither_withdrawn_nor_declined()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");
        var accepted = await AcceptAsync(ben, "anna");
        var acceptedForAnna = await anna.GetAsync(made.Url.AbsolutePath);

        var handedOver = await ben.SubmitFormAsync(accepted, "form[data-hand-over]");
        Assert.Null(handedOver.Document.QuerySelector("form[data-decline]"));
        Assert.Null((await anna.GetAsync(made.Url.AbsolutePath)).Document.QuerySelector("form[data-withdraw]"));

        var declined = await ben.SubmitFormAsync(accepted, "form[data-decline]");
        Assert.Equal(HttpStatusCode.Conflict, declined.Status);
        var withdrawn = await anna.SubmitFormAsync(acceptedForAnna, "form[data-withdraw]");
        Assert.Equal(HttpStatusCode.Conflict, withdrawn.Status);
        var again = await ben.SubmitFormAsync(accepted, "form[data-hand-over]");
        Assert.Equal(HttpStatusCode.Conflict, again.Status);
        Assert.Equal("übergeben", (await anna.GetAsync(made.Url.AbsolutePath)).Text("[data-state]"));
    }

    [Fact]
    public async Task Returning_asks_for_the_amount_used_lowers_the_remaining_amount_and_ends_the_request()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");
        await AcceptAsync(ben, "anna");
        var handedOver = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna"), "form[data-hand-over]");
        Assert.Equal("verbraucht in g", handedOver.Text("form[data-return] label"));
        Assert.Equal("Zurückgegeben", handedOver.Text("form[data-return] button"));
        Assert.Null((await anna.GetAsync(made.Url.AbsolutePath)).Document.QuerySelector("form[data-return]"));

        foreach (var wrong in new[] { "", "viel", "-5" })
        {
            var refused = await ben.SubmitFormAsync(handedOver, "form[data-return]", ("Return.Grams", wrong));
            Assert.Equal("Gib die verbrauchte Menge in ganzen Gramm an, 0 oder mehr.", refused.Text(".validation-message"));
            Assert.Equal("übergeben", refused.Text("[data-state]"));
        }

        var returned = await ben.SubmitFormAsync(handedOver, "form[data-return]", ("Return.Grams", "150"));

        Assert.Equal(made.Url.AbsolutePath, returned.Url.AbsolutePath);
        Assert.Equal("zurückgegeben", returned.Text("[data-state]"));
        Assert.Empty(returned.Document.QuerySelectorAll("form[data-return], form[data-hand-over], form[data-decline]"));
        var own = Assert.Single(Rows(await ben.GetAsync("/inventory")));
        Assert.Equal("850 g von 1.000 g", Text(own, "[data-amount]"));
        Assert.Null(own.QuerySelector("[data-unopened]"));
        Assert.Null(own.QuerySelector("[data-lent]"));
        Assert.Null(Assert.Single(Rows(await OpenFriendAsync(anna, "ben"))).QuerySelector("[data-lent]"));

        var seen = await anna.GetAsync(made.Url.AbsolutePath);
        Assert.Equal("zurückgegeben", seen.Text("[data-state]"));
        Assert.Null(seen.Document.QuerySelector("form[data-withdraw]"));
        // Ended: the same friend may ask for it anew.
        Assert.Equal("offen", (await RequestAsync(anna, "ben")).Text("[data-state]"));
    }

    [Fact]
    public async Task Once_it_is_back_the_filament_can_be_handed_over_for_the_next_request()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben);
        await RequestAsync(anna, "ben");
        await RequestAsync(carla, "ben");
        await AcceptAsync(ben, "anna");
        await AcceptAsync(ben, "carla");
        var handedOver = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna"), "form[data-hand-over]");
        await ben.SubmitFormAsync(handedOver, "form[data-return]", ("Return.Grams", "0"));

        var forCarla = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "carla"), "form[data-hand-over]");

        Assert.Equal("übergeben", forCarla.Text("[data-state]"));
        Assert.Equal("verliehen an carla", Text(Assert.Single(Rows(await ben.GetAsync("/inventory"))), "[data-lent]"));
    }

    [Fact]
    public async Task Returning_with_nothing_left_asks_whether_to_delete_the_filament()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Unopened", "false"), ("Input.RemainingGrams", "300"));
        await RequestAsync(anna, "ben");
        await AcceptAsync(ben, "anna");
        var handedOver = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna"), "form[data-hand-over]");

        // More than is left counts as all of it.
        var returned = await ben.SubmitFormAsync(handedOver, "form[data-return]", ("Return.Grams", "350"));

        Assert.Equal("/inventory/" + FilamentIdOf(Assert.Single(Rows(returned))), returned.Url.AbsolutePath);
        Assert.Equal("Filament aufgebraucht, löschen?", returned.Text("[data-question]"));
        Assert.Equal("0 g von 1.000 g", Text(Assert.Single(Rows(returned)), "[data-amount]"));
        Assert.Equal("zurückgegeben", (await OpenIncomingAsync(ben, "anna")).Text("[data-state]"));

        await ben.SubmitFormAsync(returned, "form[data-delete]");
        Assert.Empty(Rows(await ben.GetAsync("/inventory")));
        Assert.Equal("zurückgegeben", (await OpenIncomingAsync(ben, "anna")).Text("[data-state]"));
    }

    [Fact]
    public async Task Handing_over_and_returning_are_unread_for_the_requester_and_reported_to_them()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");
        await AcceptAsync(ben, "anna");
        await anna.GetAsync(made.Url.AbsolutePath);

        var handedOver = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna"), "form[data-hand-over]");
        Assert.Null(UnreadCount(handedOver));
        Assert.Equal("1", UnreadCount(await anna.GetAsync("/requests")));
        await anna.GetAsync(made.Url.AbsolutePath);

        var returned = await ben.SubmitFormAsync(handedOver, "form[data-return]", ("Return.Grams", "10"));
        Assert.Null(UnreadCount(returned));
        Assert.Equal("1", UnreadCount(await anna.GetAsync("/requests")));

        var annaId = instance.Pushes.Events.First(e => e.State == RequestState.Accepted).RecipientId;
        Assert.Equal(
            [(RequestState.HandedOver, annaId, "ben"), (RequestState.Returned, annaId, "ben")],
            instance.Pushes.Events
                .Where(e => e.State is RequestState.HandedOver or RequestState.Returned)
                .Select(e => (e.State, e.RecipientId, e.UserName)));
    }

    [Fact]
    public async Task Handed_over_and_returned_have_marks_of_their_own()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "A"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "B"));
        await RequestAsync(anna, "ben", filament: 0);
        await RequestAsync(anna, "ben", filament: 1);
        await AcceptAsync(ben, "anna", "A");
        await AcceptAsync(ben, "anna", "B");
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna", "A"), "form[data-hand-over]");
        var other = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna", "B"), "form[data-hand-over]");
        await ben.SubmitFormAsync(other, "form[data-return]", ("Return.Grams", "1"));

        var marks = RequestRows(await anna.GetAsync("/requests"), "[data-from-you]")
            .Select(row => row.QuerySelector("[data-state]")!)
            .ToDictionary(mark => mark.TextContent.Trim(), mark => mark.ClassList.Single(name => name.StartsWith("text-bg-", StringComparison.Ordinal)));
        Assert.Equal(["übergeben", "zurückgegeben"], marks.Keys.Order());
        Assert.Equal(2, marks.Values.Distinct().Count());
    }

    private static async Task<Page> AcceptAsync(Browser owner, string from, string? manufacturer = null) =>
        await owner.SubmitFormAsync(await OpenIncomingAsync(owner, from, manufacturer), "form[data-answer]", ("Answer.Action", "accept"));

    private static string? UnreadCount(Page page) => page.Text("nav[data-tabs] [data-unread-count]");

    private static string FilamentIdOf(IElement row) => row.GetAttribute("href")!.Split('/').Last();

    private static async Task<Page> RequestAsync(Browser browser, string owner, params (string Name, string Value)[] fields) =>
        await RequestAsync(browser, owner, 0, fields);

    private static async Task<Page> RequestAsync(Browser browser, string owner, int filament, params (string Name, string Value)[] fields)
    {
        var inventory = await OpenFriendAsync(browser, owner);
        var sheet = await browser.GetAsync("/" + Rows(inventory)[filament].GetAttribute("href"));
        return await browser.SubmitFormAsync(sheet, "form[data-request]", fields);
    }

    private static async Task<Page> OpenIncomingAsync(Browser browser, string from, string? manufacturer = null)
    {
        var row = RequestRows(await browser.GetAsync("/requests"), "[data-to-you]")
            .First(row => Text(row, "[data-other]") == from && (manufacturer is null || Text(row, "[data-filament-name]")!.StartsWith(manufacturer + " ", StringComparison.Ordinal)));
        return await browser.GetAsync("/" + row.GetAttribute("href"));
    }

    private static async Task<Page> OpenFriendAsync(Browser browser, string userName)
    {
        var friend = (await browser.GetAsync("/circle")).Document.QuerySelectorAll("a[data-friend]")
            .Single(link => link.TextContent.Trim() == userName);
        return await browser.GetAsync("/" + friend.GetAttribute("href"));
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
