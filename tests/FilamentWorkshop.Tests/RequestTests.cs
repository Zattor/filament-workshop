using System.Net;
using AngleSharp.Dom;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class RequestTests
{
    private const string Black = "#1a1a1a";

    [Fact]
    public async Task A_tap_on_a_friends_filament_opens_the_request_sheet_with_an_optional_amount_and_message()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ColorName", "Galaxy Black"));

        var inventory = await OpenFriendAsync(anna, "ben");
        var sheet = await anna.GetAsync("/" + Rows(inventory).Single().GetAttribute("href"));

        Assert.Equal(HttpStatusCode.OK, sheet.Status);
        Assert.NotNull(sheet.Document.QuerySelector("[data-sheet]"));
        Assert.Contains("Prusament", sheet.Text("[data-sheet] h2"));
        Assert.Contains("PETG", sheet.Text("[data-sheet] h2"));
        Assert.Equal("Galaxy Black", sheet.Text("[data-sheet] [data-color-name]"));
        var form = sheet.Document.QuerySelector("form[data-request]")!;
        Assert.Equal("Menge in g (freiwillig)", form.QuerySelector("label[for=request-grams]")?.TextContent.Trim());
        Assert.Equal("Nachricht (freiwillig)", form.QuerySelector("label[for=request-message]")?.TextContent.Trim());
        Assert.Equal("Anfragen", form.QuerySelector("button[type=submit]")?.TextContent.Trim());
        Assert.Equal("ben", sheet.Text("h1"));
        Assert.Single(Rows(sheet));
    }

    [Fact]
    public async Task A_request_appears_from_you_for_the_requester_and_to_you_for_the_owner()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ColorName", "Galaxy Black"));

        var made = await RequestAsync(anna, "ben", ("Request.Grams", "200"), ("Request.Message", "Für ein Gehäuse"));

        Assert.Equal("offen", made.Text("[data-state]"));
        var fromAnna = await anna.GetAsync("/requests");
        Assert.Empty(RequestRows(fromAnna, "[data-to-you]"));
        var row = Assert.Single(RequestRows(fromAnna, "[data-from-you]"));
        Assert.Equal(
            ["Prusament PETG", "Galaxy Black", "ben", "200 g", "offen"],
            new[] { "[data-filament-name]", "[data-color-name]", "[data-other]", "[data-grams]", "[data-state]" }.Select(selector => Text(row, selector)));
        Assert.Contains(Black, row.QuerySelector("[data-color-value]")!.GetAttribute("style"));

        var toBen = await ben.GetAsync("/requests");
        Assert.Empty(RequestRows(toBen, "[data-from-you]"));
        var incoming = Assert.Single(RequestRows(toBen, "[data-to-you]"));
        Assert.Equal("anna", Text(incoming, "[data-other]"));
        Assert.Equal("offen", Text(incoming, "[data-state]"));
        Assert.Equal("An dich", toBen.Text("[data-to-you] h2"));
        Assert.Equal("Von dir", toBen.Text("[data-from-you] h2"));
    }

    [Fact]
    public async Task Amount_and_message_may_be_left_out_and_a_wrong_amount_is_refused()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);

        var refused = await RequestAsync(anna, "ben", ("Request.Grams", "viel"));
        Assert.Equal("Gib die Menge in ganzen Gramm an, mindestens 1, oder lass sie leer.", refused.Text(".validation-message"));
        Assert.Empty(RequestRows(await anna.GetAsync("/requests"), "[data-from-you]"));

        var made = await RequestAsync(anna, "ben");
        Assert.Equal("offen", made.Text("[data-state]"));
        Assert.Null(made.Document.QuerySelector("[data-grams]"));
        Assert.Null(made.Document.QuerySelector("[data-message]"));
        var row = Assert.Single(RequestRows(await anna.GetAsync("/requests"), "[data-from-you]"));
        Assert.Null(Text(row, "[data-grams]"));
    }

    [Fact]
    public async Task The_request_keeps_its_own_copy_of_manufacturer_material_colour_name_and_colour_value()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var own = await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ColorName", "Galaxy Black"));
        var made = await RequestAsync(anna, "ben");

        var form = await ben.GetAsync("/" + Rows(own).Single().GetAttribute("href") + "/edit");
        await ben.SubmitFormAsync(form, "form",
            ("Input.Manufacturer", "eSun"), ("Input.Material", "PLA"), ("Input.ColorName", "Rot"), ("Input.Color", "#ff0000"));

        var detail = await anna.GetAsync(made.Url.PathAndQuery);
        Assert.Equal("Prusament PETG", detail.Text("[data-filament-name]"));
        Assert.Equal("Galaxy Black", detail.Text("[data-color-name]"));
        Assert.Contains(Black, detail.Document.QuerySelector("[data-color-value]")!.GetAttribute("style"));
        var row = Assert.Single(RequestRows(await ben.GetAsync("/requests"), "[data-to-you]"));
        Assert.Equal("Prusament PETG", Text(row, "[data-filament-name]"));
    }

    [Fact]
    public async Task Only_what_the_requester_can_see_can_be_requested()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var own = await AddSomeFilamentAsync(ben);
        var path = "/" + Rows(await OpenFriendAsync(anna, "ben")).Single().GetAttribute("href");
        var sheet = await anna.GetAsync(path);

        // Ben hides it while the sheet is open.
        var form = await ben.GetAsync("/" + Rows(own).Single().GetAttribute("href") + "/edit");
        await ben.SubmitFormAsync(form, "form", ("Input.Hidden", "true"));

        // The sheet is gone, and with it the form the request was sent from.
        var refused = await anna.SubmitFormAsync(sheet, "form[data-request]");
        Assert.Equal(HttpStatusCode.BadRequest, refused.Status);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.GetAsync(path)).Status);
        Assert.Empty(RequestRows(await anna.GetAsync("/requests"), "[data-from-you]"));
        Assert.Empty(RequestRows(await ben.GetAsync("/requests"), "[data-to-you]"));

        // Nor one's own filament, nor one under another owner's address.
        var ownPath = "/" + Rows(own).Single().GetAttribute("href");
        var filamentId = ownPath.Split('/').Last();
        var benId = path.Split('/')[2];
        Assert.Equal(HttpStatusCode.NotFound, (await ben.GetAsync($"/circle/{benId}/{filamentId}")).Status);
    }

    [Fact]
    public async Task A_friend_taken_out_of_the_sharing_cannot_request()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var path = "/" + Rows(await OpenFriendAsync(anna, "ben")).Single().GetAttribute("href");
        var sheet = await anna.GetAsync(path);

        var sharing = await ben.GetAsync("/sharing");
        var annaSwitch = sharing.Document.QuerySelectorAll("[data-sharing-friend]")
            .Single(friend => friend.QuerySelector("[data-user-name]")?.TextContent.Trim() == "anna")
            .QuerySelector("button[role=switch]")!;
        await ben.SubmitFormAsync(sharing, "form[data-sharing]", (annaSwitch.GetAttribute("name")!, annaSwitch.GetAttribute("value")!));

        Assert.Equal(HttpStatusCode.NotFound, (await anna.GetAsync(path)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await anna.SubmitFormAsync(sheet, "form[data-request]")).Status);
        Assert.Empty(RequestRows(await ben.GetAsync("/requests"), "[data-to-you]"));
    }

    [Fact]
    public async Task A_hit_of_the_search_in_the_circle_opens_the_request_sheet_too()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));

        var found = await anna.SubmitFormAsync(await anna.GetAsync("/circle"), "form[data-search]", ("q", "prusa"));
        var sheet = await anna.GetAsync("/" + found.Document.QuerySelector("[data-hit]")!.GetAttribute("href"));
        var made = await anna.SubmitFormAsync(sheet, "form[data-request]");

        Assert.Equal("offen", made.Text("[data-state]"));
        Assert.Equal("anna", Text(Assert.Single(RequestRows(await ben.GetAsync("/requests"), "[data-to-you]")), "[data-other]"));
    }

    [Fact]
    public async Task A_used_up_filament_cannot_be_requested()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var own = await AddSomeFilamentAsync(ben);
        var sheet = await anna.GetAsync("/" + Rows(await OpenFriendAsync(anna, "ben")).Single().GetAttribute("href"));

        var benSheet = await ben.GetAsync("/" + Rows(own).Single().GetAttribute("href"));
        await ben.SubmitFormAsync(benSheet, "form[data-set-remaining]", ("Remaining.Grams", "0"));

        Assert.Equal(HttpStatusCode.BadRequest, (await anna.SubmitFormAsync(sheet, "form[data-request]")).Status);
        Assert.Empty(RequestRows(await anna.GetAsync("/requests"), "[data-from-you]"));
    }

    [Fact]
    public async Task There_is_at_most_one_running_request_per_requester_and_filament_but_several_friends_may_ask_at_once()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben);
        var path = "/" + Rows(await OpenFriendAsync(anna, "ben")).Single().GetAttribute("href");
        var sheet = await anna.GetAsync(path);

        var first = await anna.SubmitFormAsync(sheet, "form[data-request]");
        var second = await anna.SubmitFormAsync(sheet, "form[data-request]");

        Assert.Single(RequestRows(await anna.GetAsync("/requests"), "[data-from-you]"));
        Assert.Equal(HttpStatusCode.BadRequest, second.Status);
        var again = await anna.GetAsync(path);
        Assert.Null(again.Document.QuerySelector("form[data-request]"));
        Assert.Equal("Du hast dieses Filament schon angefragt.", again.Text("[data-running]"));
        Assert.Equal(first.Url.AbsolutePath, "/" + again.Document.QuerySelector("[data-running] a")!.GetAttribute("href"));

        await RequestAsync(carla, "ben");
        Assert.Equal(["anna", "carla"], RequestRows(await ben.GetAsync("/requests"), "[data-to-you]").Select(row => Text(row, "[data-other]")).Order());

        // Once it is over, the same filament may be asked for anew.
        await anna.SubmitFormAsync(first, "form[data-withdraw]");
        var anew = await anna.GetAsync(path);
        Assert.NotNull(anew.Document.QuerySelector("form[data-request]"));
        await anna.SubmitFormAsync(anew, "form[data-request]");
        Assert.Equal(2, RequestRows(await anna.GetAsync("/requests"), "[data-from-you]").Length);
    }

    [Fact]
    public async Task The_detail_page_shows_filament_state_amount_and_message_and_to_the_owner_their_remaining_amount()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"),
            ("Input.ColorName", "Galaxy Black"), ("Input.Unopened", "false"), ("Input.RemainingGrams", "640"));
        var made = await RequestAsync(anna, "ben", ("Request.Grams", "1200"), ("Request.Message", "Für ein Gehäuse"));

        Assert.Equal("Anfragen", made.Text("nav[data-tabs] a[aria-current=page]"));
        Assert.Equal("requests", made.Document.QuerySelector("a[data-back]")?.GetAttribute("href"));
        Assert.Equal("Prusament PETG", made.Text("[data-filament-name]"));
        Assert.Equal("Galaxy Black", made.Text("[data-color-name]"));
        Assert.Equal("offen", made.Text("[data-state]"));
        Assert.Equal("1.200 g", made.Text("[data-grams]"));
        Assert.Equal("Für ein Gehäuse", made.Text("[data-message]"));
        Assert.Equal("ben", made.Text("[data-other]"));
        Assert.Null(made.Document.QuerySelector("[data-own-remaining]"));

        var incoming = await OpenIncomingAsync(ben);
        Assert.Equal("anna", incoming.Text("[data-other]"));
        Assert.Equal("1.200 g", incoming.Text("[data-grams]"));
        Assert.Equal("Für ein Gehäuse", incoming.Text("[data-message]"));
        Assert.Equal("Deine Restmenge: 640 g", incoming.Text("[data-own-remaining]"));
    }

    [Fact]
    public async Task The_owner_accepts_an_open_request_with_a_reply_and_the_remaining_amount_stays_as_it_was()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben, ("Input.Unopened", "false"), ("Input.RemainingGrams", "640"));
        await RequestAsync(anna, "ben", ("Request.Grams", "200"));
        await RequestAsync(carla, "ben", ("Request.Grams", "300"));

        var incoming = await OpenIncomingAsync(ben, "anna");
        var accepted = await ben.SubmitFormAsync(incoming, "form[data-answer]", ("Answer.Action", "accept"), ("Answer.Reply", "Hol es dir am Freitag"));

        Assert.Equal("angenommen", accepted.Text("[data-state]"));
        Assert.Equal("Hol es dir am Freitag", accepted.Text("[data-reply]"));
        Assert.Equal("Deine Restmenge: 640 g", accepted.Text("[data-own-remaining]"));
        // Nothing is reserved: the next friend's request can be accepted as well.
        var other = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "carla"), "form[data-answer]", ("Answer.Action", "accept"));
        Assert.Equal("angenommen", other.Text("[data-state]"));
        Assert.Equal("Deine Restmenge: 640 g", other.Text("[data-own-remaining]"));
        Assert.Equal("640 g von 1.000 g", Text(Rows(await ben.GetAsync("/inventory")).Single(), "[data-amount]"));
        Assert.Equal("640 g von 1.000 g", Text(Rows(await OpenFriendAsync(anna, "ben")).Single(), "[data-amount]"));

        var seen = await OpenOutgoingAsync(anna);
        Assert.Equal("angenommen", seen.Text("[data-state]"));
        Assert.Equal("Hol es dir am Freitag", seen.Text("[data-reply]"));
    }

    [Fact]
    public async Task The_owner_declines_an_open_request_and_may_decline_an_accepted_one_later()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben);
        await RequestAsync(anna, "ben");
        await RequestAsync(carla, "ben");

        var declined = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna"), "form[data-answer]", ("Answer.Action", "decline"), ("Answer.Reply", "Brauche ich selbst"));
        Assert.Equal("abgelehnt", declined.Text("[data-state]"));
        Assert.Equal("Brauche ich selbst", declined.Text("[data-reply]"));
        Assert.Empty(declined.Document.QuerySelectorAll("form[data-answer], form[data-decline], form[data-withdraw]"));

        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "carla"), "form[data-answer]", ("Answer.Action", "accept"));
        Assert.Null(accepted.Document.QuerySelector("button[value=accept]"));
        var later = await ben.SubmitFormAsync(accepted, "form[data-decline]", ("Decline.Reply", "Doch nicht"));
        Assert.Equal("abgelehnt", later.Text("[data-state]"));
        Assert.Equal("Doch nicht", later.Text("[data-reply]"));

        var seen = await OpenOutgoingAsync(carla);
        Assert.Equal("abgelehnt", seen.Text("[data-state]"));
        Assert.Equal("Doch nicht", seen.Text("[data-reply]"));
        Assert.Null(seen.Document.QuerySelector("form[data-withdraw]"));
    }

    [Fact]
    public async Task The_requester_withdraws_an_open_or_an_accepted_request()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"));

        var open = await RequestAsync(anna, "ben", filament: 0);
        Assert.Empty(open.Document.QuerySelectorAll("form[data-answer], form[data-decline]"));
        var withdrawn = await anna.SubmitFormAsync(open, "form[data-withdraw]");
        Assert.Equal("zurückgezogen", withdrawn.Text("[data-state]"));
        Assert.Null(withdrawn.Document.QuerySelector("form[data-withdraw]"));

        var second = await RequestAsync(anna, "ben", filament: 1);
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna", "Prusament"), "form[data-answer]", ("Answer.Action", "accept"));
        var accepted = await anna.GetAsync(second.Url.PathAndQuery);
        Assert.Equal("angenommen", accepted.Text("[data-state]"));
        Assert.Equal("zurückgezogen", (await anna.SubmitFormAsync(accepted, "form[data-withdraw]")).Text("[data-state]"));

        Assert.Equal(["zurückgezogen", "zurückgezogen"], RequestRows(await ben.GetAsync("/requests"), "[data-to-you]").Select(row => Text(row, "[data-state]")));
    }

    [Fact]
    public async Task Transitions_the_table_does_not_allow_are_refused_and_leave_the_request_as_it_was()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");
        var path = made.Url.AbsolutePath;
        // Pages loaded while the request was open, and sent from after it moved on, as from a tab left open.
        var openForOwner = await OpenIncomingAsync(ben);
        var openForRequester = await anna.GetAsync(path);

        // An accepted request cannot be accepted again.
        await ben.SubmitFormAsync(openForOwner, "form[data-answer]", ("Answer.Action", "accept"), ("Answer.Reply", "Klar"));
        await AssertRefusedAsync(await ben.SubmitFormAsync(openForOwner, "form[data-answer]", ("Answer.Action", "accept")), "angenommen");

        // A declined one can be neither accepted, nor declined again, nor withdrawn. Declining without
        // a reply leaves none: the words of the acceptance do not stand next to "abgelehnt".
        await ben.SubmitFormAsync(await ben.GetAsync(path), "form[data-decline]");
        await AssertRefusedAsync(await ben.SubmitFormAsync(openForOwner, "form[data-answer]", ("Answer.Action", "accept")), "abgelehnt");
        await AssertRefusedAsync(await ben.SubmitFormAsync(openForOwner, "form[data-answer]", ("Answer.Action", "decline"), ("Answer.Reply", "Nein")), "abgelehnt");
        await AssertRefusedAsync(await anna.SubmitFormAsync(openForRequester, "form[data-withdraw]"), "abgelehnt");
        Assert.Null((await anna.GetAsync(path)).Text("[data-reply]"));

        // A withdrawn one can be neither answered nor withdrawn again.
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"));
        var second = await RequestAsync(anna, "ben", filament: 0);
        var secondForOwner = await ben.GetAsync(second.Url.AbsolutePath);
        await anna.SubmitFormAsync(second, "form[data-withdraw]");
        await AssertRefusedAsync(await ben.SubmitFormAsync(secondForOwner, "form[data-answer]", ("Answer.Action", "accept")), "zurückgezogen");
        await AssertRefusedAsync(await ben.SubmitFormAsync(secondForOwner, "form[data-answer]", ("Answer.Action", "decline")), "zurückgezogen");
        await AssertRefusedAsync(await anna.SubmitFormAsync(second, "form[data-withdraw]"), "zurückgezogen");

        async Task AssertRefusedAsync(Page refused, string state)
        {
            Assert.Equal(HttpStatusCode.Conflict, refused.Status);
            Assert.Equal("Das geht bei dieser Anfrage nicht mehr.", refused.Text("[data-refused]"));
            Assert.Equal(state, refused.Text("[data-state]"));
            Assert.Equal(state, (await anna.GetAsync(refused.Url.AbsolutePath)).Text("[data-state]"));
        }
    }

    [Fact]
    public async Task Each_side_can_take_only_its_own_transitions()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben");
        var path = made.Url.AbsolutePath;
        var annaToken = Token(made);
        var benToken = Token(await OpenIncomingAsync(ben));

        // The requester cannot answer their own request, the owner cannot withdraw it: their pages offer no such form.
        Assert.Equal(HttpStatusCode.BadRequest, (await anna.PostAsync(path, ("_handler", "answer"), ("__RequestVerificationToken", annaToken), ("Answer.Action", "accept"))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await anna.PostAsync(path, ("_handler", "decline"), ("__RequestVerificationToken", annaToken))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await ben.PostAsync(path, ("_handler", "withdraw"), ("__RequestVerificationToken", benToken))).Status);
        Assert.Equal("offen", (await anna.GetAsync(path)).Text("[data-state]"));
    }

    [Fact]
    public async Task Only_owner_and_requester_see_a_request()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(carla, "ben");
        var path = made.Url.AbsolutePath;

        Assert.Equal(HttpStatusCode.OK, (await ben.GetAsync(path)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.GetAsync(path)).Status);
        Assert.Empty(RequestRows(await anna.GetAsync("/requests"), "[data-to-you], [data-from-you]"));
        // Nor can a third party move it on: the page offers them no form to send.
        var annaToken = Token(await anna.GetAsync("/more"));
        Assert.Equal(HttpStatusCode.BadRequest, (await anna.PostAsync(path, ("_handler", "answer"), ("__RequestVerificationToken", annaToken), ("Answer.Action", "accept"))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await anna.PostAsync(path, ("_handler", "decline"), ("__RequestVerificationToken", annaToken))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await anna.PostAsync(path, ("_handler", "withdraw"), ("__RequestVerificationToken", annaToken))).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.GetAsync($"/requests/{Guid.NewGuid()}")).Status);
        Assert.Equal("/login", (await instance.NewBrowser().GetAsync(path)).Url.AbsolutePath);
        Assert.Equal("offen", (await carla.GetAsync(path)).Text("[data-state]"));
    }

    [Fact]
    public async Task Each_state_has_its_own_coloured_mark()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        foreach (var manufacturer in new[] { "A", "B", "C", "D" })
        {
            await AddSomeFilamentAsync(ben, ("Input.Manufacturer", manufacturer));
        }

        await RequestAsync(anna, "ben", filament: 0);
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna", "A"), "form[data-answer]", ("Answer.Action", "accept"));
        await RequestAsync(anna, "ben", filament: 1);
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna", "B"), "form[data-answer]", ("Answer.Action", "decline"));
        await anna.SubmitFormAsync(await RequestAsync(anna, "ben", filament: 2), "form[data-withdraw]");
        await RequestAsync(anna, "ben", filament: 3);

        var marks = RequestRows(await anna.GetAsync("/requests"), "[data-from-you]")
            .Select(row => row.QuerySelector("[data-state]")!)
            .ToDictionary(mark => mark.TextContent.Trim(), mark => mark.ClassList.Single(name => name.StartsWith("text-bg-", StringComparison.Ordinal)));
        Assert.Equal(["abgelehnt", "angenommen", "offen", "zurückgezogen"], marks.Keys.Order());
        Assert.Equal(4, marks.Values.Distinct().Count());
    }

    private static string Token(Page page) =>
        page.Document.QuerySelector("input[name=__RequestVerificationToken]")?.GetAttribute("value")
        ?? throw new InvalidOperationException($"No antiforgery token on {page.Url}.");

    /// <summary>Opens the sheet of a friend's filament, fills it in and sends it; returns the page it leads to.</summary>
    private static async Task<Page> RequestAsync(Browser browser, string owner, params (string Name, string Value)[] fields) =>
        await RequestAsync(browser, owner, 0, fields);

    private static async Task<Page> RequestAsync(Browser browser, string owner, int filament, params (string Name, string Value)[] fields)
    {
        var inventory = await OpenFriendAsync(browser, owner);
        var sheet = await browser.GetAsync("/" + Rows(inventory)[filament].GetAttribute("href"));
        return await browser.SubmitFormAsync(sheet, "form[data-request]", fields);
    }

    /// <summary>The detail page of the request to this user from the given friend, about the filament of that manufacturer if given.</summary>
    private static async Task<Page> OpenIncomingAsync(Browser browser, string from = "anna", string? manufacturer = null)
    {
        var row = RequestRows(await browser.GetAsync("/requests"), "[data-to-you]")
            .First(row => Text(row, "[data-other]") == from && (manufacturer is null || Text(row, "[data-filament-name]")!.StartsWith(manufacturer + " ", StringComparison.Ordinal)));
        return await browser.GetAsync("/" + row.GetAttribute("href"));
    }

    private static async Task<Page> OpenOutgoingAsync(Browser browser)
    {
        var row = RequestRows(await browser.GetAsync("/requests"), "[data-from-you]").First();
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
                ("Input.ColorName", "Schwarz"), ("Input.Color", Black),
            }.Where(given => fields.All(field => field.Name != given.Item1)),
            .. fields,
        ]);
}
