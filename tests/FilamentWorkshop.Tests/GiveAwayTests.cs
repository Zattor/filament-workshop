using System.Net;
using AngleSharp.Dom;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>
/// "Abgeben": the owner of an accepted request gives away part of the filament, or the whole filament,
/// which then moves into the requester's inventory.
/// </summary>
public class GiveAwayTests
{
    [Fact]
    public async Task An_accepted_request_offers_giving_part_and_giving_the_whole_filament_and_the_amount_only_after_a_tap()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        var made = await RequestAsync(anna, "ben", ("Request.Grams", "200"));

        var open = await OpenIncomingAsync(ben);
        Assert.Null(open.Document.QuerySelector("[data-give-part]"));
        Assert.Null(open.Document.QuerySelector("form[data-give-whole]"));

        var accepted = await ben.SubmitFormAsync(open, "form[data-answer]", ("Answer.Action", "accept"));

        var actions = accepted.Document.QuerySelector("[data-give-actions]")!;
        Assert.Equal("Teilmenge abgeben", Text(actions, "[data-give-part]"));
        Assert.Equal("Ganzes Filament verschenken", Text(actions, "form[data-give-whole] button"));
        Assert.Equal(
            actions.QuerySelector("[data-give-part]")!.ClassName,
            actions.QuerySelector("form[data-give-whole] button")!.ClassName);
        Assert.Null(accepted.Document.QuerySelector("form[data-give-part-form]"));

        var tapped = await ben.GetAsync("/" + actions.QuerySelector("[data-give-part]")!.GetAttribute("href"));
        Assert.Equal("200", tapped.Document.QuerySelector("form[data-give-part-form] input[name='GivePart.Grams']")?.GetAttribute("value"));
        Assert.Equal("Abgeben", Text(tapped.Document.QuerySelector("form[data-give-part-form]")!, "button"));

        // The requester is offered neither.
        var annasView = await anna.GetAsync(made.Url.AbsolutePath);
        Assert.Null(annasView.Document.QuerySelector("[data-give-actions]"));
        Assert.Null((await anna.GetAsync(made.Url.AbsolutePath + "?give=part")).Document.QuerySelector("form[data-give-part-form]"));
    }

    [Fact]
    public async Task Giving_part_lowers_the_owners_remaining_amount_and_the_requester_gets_nothing_in_their_inventory()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ColorName", "Galaxy Black"));
        var annaId = await FriendIdAsync(ben, "anna");
        var made = await RequestAsync(anna, "ben", ("Request.Grams", "200"));
        var requestId = Id(made);
        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben), "form[data-answer]", ("Answer.Action", "accept"));

        var given = await GivePartAsync(ben, accepted);

        Assert.Equal($"/requests/{requestId}", given.Url.AbsolutePath);
        Assert.Equal("abgegeben", given.Text("[data-state]"));
        Assert.Null(given.Document.QuerySelector("[data-give-actions]"));
        var bens = Assert.Single(Rows(await ben.GetAsync("/inventory")));
        Assert.Equal("800 g von 1.000 g", Text(bens, "[data-amount]"));
        Assert.Null(bens.QuerySelector("[data-unopened]"));
        Assert.Empty(Rows(await anna.GetAsync("/inventory")));

        // It is unread for Anna and reported to her.
        var fromAnna = Assert.Single(RequestRows(await anna.GetAsync("/requests"), "[data-from-you]"));
        Assert.True(fromAnna.HasAttribute("data-unread"));
        Assert.Equal("abgegeben", Text(fromAnna, "[data-state]"));
        Assert.Equal(
            new RequestEvent(annaId, requestId, RequestState.GivenAway, "ben", "Prusament", "PETG", "Galaxy Black"),
            instance.Pushes.Events.Last());
        Assert.Null((await ben.GetAsync("/requests")).Text("nav[data-tabs] [data-unread-count]"));
    }

    [Fact]
    public async Task Giving_part_takes_the_amount_given_and_refuses_one_that_is_none()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.NominalWeightGrams", "2.000"));
        await RequestAsync(anna, "ben");
        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben), "form[data-answer]", ("Answer.Action", "accept"));

        // No amount was asked for, so none is filled in.
        var tapped = await ben.GetAsync("/" + accepted.Document.QuerySelector("[data-give-part]")!.GetAttribute("href"));
        Assert.Equal(string.Empty, tapped.Document.QuerySelector("input[name='GivePart.Grams']")?.GetAttribute("value") ?? string.Empty);

        var refused = await ben.SubmitFormAsync(tapped, "form[data-give-part-form]", ("GivePart.Grams", "0"));
        Assert.Equal(HttpStatusCode.BadRequest, refused.Status);
        Assert.Equal("Gib die Menge in ganzen Gramm an, mindestens 1.", refused.Text("form[data-give-part-form] .validation-message"));
        Assert.Equal("angenommen", refused.Text("[data-state]"));

        var given = await ben.SubmitFormAsync(refused, "form[data-give-part-form]", ("GivePart.Grams", "1.000"));
        Assert.Equal("abgegeben", given.Text("[data-state]"));
        Assert.Equal("1.000 g von 2.000 g", Text(Rows(await ben.GetAsync("/inventory")).Single(), "[data-amount]"));
    }

    [Fact]
    public async Task Giving_part_down_to_0_g_asks_whether_to_delete_the_filament_as_maintaining_the_remaining_amount_does()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Unopened", "false"), ("Input.RemainingGrams", "150"));
        var made = await RequestAsync(anna, "ben", ("Request.Grams", "200"));
        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben), "form[data-answer]", ("Answer.Action", "accept"));

        // More than is left leaves nothing.
        var question = await GivePartAsync(ben, accepted);

        var filamentId = Rows(await ben.GetAsync("/inventory")).Single().GetAttribute("href")!.Split('/').Last();
        Assert.Equal($"/inventory/{filamentId}", question.Url.AbsolutePath);
        Assert.Equal("Filament aufgebraucht, löschen?", question.Text("[data-question]"));
        Assert.Equal("0 g von 1.000 g", Text(Rows(question).Single(), "[data-amount]"));
        Assert.Equal("abgegeben", (await anna.GetAsync(made.Url.AbsolutePath)).Text("[data-state]"));

        var deleted = await ben.SubmitFormAsync(question, "form[data-delete]");
        Assert.Empty(Rows(deleted));
        Assert.Equal("abgegeben", (await anna.GetAsync(made.Url.AbsolutePath)).Text("[data-state]"));
    }

    [Fact]
    public async Task Giving_the_whole_filament_moves_it_with_every_detail_into_the_requesters_inventory_not_hidden()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben,
            ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ProductName", "Galaxy"),
            ("Input.ColorName", "Galaxy Black"), ("Input.NominalWeightGrams", "750"), ("Input.Note", "aus dem Sammelkauf"));
        var annaId = await FriendIdAsync(ben, "anna");
        var made = await RequestAsync(anna, "ben");
        var requestId = Id(made);
        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben), "form[data-answer]", ("Answer.Action", "accept"));

        // Hiding it would have let the request lapse, so it is not hidden now; Anna gets it not hidden either.
        var filamentPath = "/" + Rows(await ben.GetAsync("/inventory")).Single().GetAttribute("href");

        var given = await ben.SubmitFormAsync(accepted, "form[data-give-whole]");

        Assert.Equal("abgegeben", given.Text("[data-state]"));
        Assert.Empty(Rows(await ben.GetAsync("/inventory")));
        var annas = Assert.Single(Rows(await anna.GetAsync("/inventory")));
        Assert.Equal(filamentPath, "/" + annas.GetAttribute("href"));
        Assert.Equal(
            ["Prusament", "PETG", "Galaxy", "Galaxy Black", "750 g von 750 g"],
            new[] { "[data-manufacturer]", "[data-material]", "[data-product-name]", "[data-color-name]", "[data-amount]" }.Select(selector => Text(annas, selector)));
        Assert.NotNull(annas.QuerySelector("[data-unopened]"));
        Assert.Null(annas.QuerySelector("[data-hidden]"));
        var edit = await anna.GetAsync(filamentPath + "/edit");
        Assert.Equal("aus dem Sammelkauf", edit.Text("textarea[name='Input.Note']"));
        Assert.Equal(HttpStatusCode.NotFound, (await ben.GetAsync(filamentPath)).Status);

        // Ben's request stays readable, without a remaining amount of his own.
        Assert.Null(given.Document.QuerySelector("[data-own-remaining]"));
        Assert.True(Assert.Single(RequestRows(await anna.GetAsync("/requests"), "[data-from-you]")).HasAttribute("data-unread"));
        Assert.Equal(
            new RequestEvent(annaId, requestId, RequestState.GivenAway, "ben", "Prusament", "PETG", "Galaxy Black"),
            instance.Pushes.Events.Last());
    }

    [Fact]
    public async Task Giving_the_whole_filament_makes_the_other_open_and_accepted_requests_for_it_lapse_unread_for_their_requesters()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        var dora = await instance.SignUpAsync(TestUser.Named("dora"));
        var emil = await instance.SignUpAsync(TestUser.Named("emil"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ColorName", "Galaxy Black"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"));
        var carlaId = await FriendIdAsync(ben, "carla");
        var doraId = await FriendIdAsync(ben, "dora");

        var annas = await RequestAsync(anna, "ben", filament: 0);
        var carlas = await RequestAsync(carla, "ben", filament: 0);
        var doras = await RequestAsync(dora, "ben", filament: 0);
        var emils = await RequestAsync(emil, "ben", filament: 0);
        var carlasOther = await RequestAsync(carla, "ben", filament: 1);
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "dora"), "form[data-answer]", ("Answer.Action", "accept"));
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "emil"), "form[data-answer]", ("Answer.Action", "decline"));
        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna"), "form[data-answer]", ("Answer.Action", "accept"));
        await OpenIncomingAsync(ben, "carla", "eSun");
        await OpenIncomingAsync(ben, "carla", "Prusament");
        await carla.GetAsync(carlas.Url.AbsolutePath);
        await dora.GetAsync(doras.Url.AbsolutePath);
        await emil.GetAsync(emils.Url.AbsolutePath);
        var reported = instance.Pushes.Events.Count;

        await ben.SubmitFormAsync(accepted, "form[data-give-whole]");

        // Anna learns it is given to her, Carla and Dora that theirs lapsed; Emil's was over already.
        var newEvents = instance.Pushes.Events.Skip(reported).ToList();
        Assert.Equal(3, newEvents.Count);
        Assert.Contains(new RequestEvent(carlaId, Id(carlas), RequestState.Lapsed, null, "eSun", "PLA", "Schwarz"), newEvents);
        Assert.Contains(new RequestEvent(doraId, Id(doras), RequestState.Lapsed, null, "eSun", "PLA", "Schwarz"), newEvents);

        // Unread for the requesters, who did nothing, but not for Ben, who gave it away.
        Assert.Equal("1", await UnreadCountAsync(dora));
        Assert.Equal("1", await UnreadCountAsync(carla));
        Assert.Null(await UnreadCountAsync(emil));
        Assert.Null(await UnreadCountAsync(ben));
        Assert.True(RequestRows(await carla.GetAsync("/requests"), "[data-from-you]")
            .Single(row => Text(row, "[data-state]") == "hinfällig").HasAttribute("data-unread"));

        Assert.Equal("hinfällig", (await carla.GetAsync(carlas.Url.AbsolutePath)).Text("[data-state]"));
        Assert.Equal("hinfällig", (await dora.GetAsync(doras.Url.AbsolutePath)).Text("[data-state]"));
        Assert.Equal("abgelehnt", (await emil.GetAsync(emils.Url.AbsolutePath)).Text("[data-state]"));
        Assert.Equal("offen", (await carla.GetAsync(carlasOther.Url.AbsolutePath)).Text("[data-state]"));
        Assert.Equal("abgegeben", (await anna.GetAsync(annas.Url.AbsolutePath)).Text("[data-state]"));
    }

    [Fact]
    public async Task Giving_away_is_refused_unless_the_request_is_accepted()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben);
        await RequestAsync(anna, "ben", ("Request.Grams", "200"));
        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben), "form[data-answer]", ("Answer.Action", "accept"));
        var tapped = await ben.GetAsync("/" + accepted.Document.QuerySelector("[data-give-part]")!.GetAttribute("href"));
        await ben.SubmitFormAsync(accepted, "form[data-give-whole]");

        var again = await ben.SubmitFormAsync(accepted, "form[data-give-whole]");
        var part = await ben.SubmitFormAsync(tapped, "form[data-give-part-form]");

        Assert.Equal(HttpStatusCode.Conflict, again.Status);
        Assert.Equal(HttpStatusCode.Conflict, part.Status);
        Assert.NotNull(part.Document.QuerySelector("[data-refused]"));
        Assert.Equal("1.000 g von 1.000 g", Text(Rows(await anna.GetAsync("/inventory")).Single(), "[data-amount]"));
    }

    [Fact]
    public async Task Giving_away_waits_while_the_filament_is_lent_for_another_request()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben);
        await RequestAsync(anna, "ben", ("Request.Grams", "200"));
        await RequestAsync(carla, "ben");
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "carla"), "form[data-answer]", ("Answer.Action", "accept"));
        var accepted = await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "anna"), "form[data-answer]", ("Answer.Action", "accept"));
        var tapped = await ben.GetAsync("/" + accepted.Document.QuerySelector("[data-give-part]")!.GetAttribute("href"));
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "carla"), "form[data-hand-over]");

        var lent = await ben.GetAsync(accepted.Url.AbsolutePath);
        Assert.Null(lent.Document.QuerySelector("[data-give-actions]"));
        Assert.Null((await ben.GetAsync(tapped.Url.PathAndQuery)).Document.QuerySelector("form[data-give-part-form]"));
        Assert.Equal("Das Filament ist gerade verliehen. Übergeben oder abgeben kannst du es erst, wenn es zurück ist.", lent.Text("[data-lent-hint]"));

        var whole = await ben.SubmitFormAsync(accepted, "form[data-give-whole]");
        var part = await ben.SubmitFormAsync(tapped, "form[data-give-part-form]");

        Assert.Equal(HttpStatusCode.Conflict, whole.Status);
        Assert.Equal(HttpStatusCode.Conflict, part.Status);
        Assert.Equal(lent.Text("[data-lent-hint]"), part.Text("[data-refused]"));
        Assert.Equal("angenommen", part.Text("[data-state]"));
        Assert.Equal("1.000 g von 1.000 g", Text(Rows(await ben.GetAsync("/inventory")).Single(), "[data-amount]"));
        Assert.Empty(Rows(await anna.GetAsync("/inventory")));
    }

    private static Guid Id(Page request) => Guid.Parse(request.Url.AbsolutePath.Split('/').Last());

    private static async Task<string?> UnreadCountAsync(Browser browser) =>
        (await browser.GetAsync("/inventory")).Text("nav[data-tabs] [data-unread-count]");

    /// <summary>Taps "Teilmenge abgeben" and gives the amount filled in, or the one stated.</summary>
    private static async Task<Page> GivePartAsync(Browser browser, Page accepted, string? grams = null)
    {
        var tapped = await browser.GetAsync("/" + accepted.Document.QuerySelector("[data-give-part]")!.GetAttribute("href"));
        return grams is null
            ? await browser.SubmitFormAsync(tapped, "form[data-give-part-form]")
            : await browser.SubmitFormAsync(tapped, "form[data-give-part-form]", ("GivePart.Grams", grams));
    }

    private static async Task<Guid> FriendIdAsync(Browser browser, string userName) =>
        Guid.Parse((await FriendLinkAsync(browser, userName)).GetAttribute("href")!.Split('/').Last());

    private static async Task<IElement> FriendLinkAsync(Browser browser, string userName) =>
        (await browser.GetAsync("/circle")).Document.QuerySelectorAll("a[data-friend]")
            .Single(link => link.TextContent.Trim() == userName);

    private static async Task<Page> RequestAsync(Browser browser, string owner, params (string Name, string Value)[] fields) =>
        await RequestAsync(browser, owner, 0, fields);

    private static async Task<Page> RequestAsync(Browser browser, string owner, int filament, params (string Name, string Value)[] fields)
    {
        var inventory = await browser.GetAsync("/" + (await FriendLinkAsync(browser, owner)).GetAttribute("href"));
        var sheet = await browser.GetAsync("/" + Rows(inventory)[filament].GetAttribute("href"));
        return await browser.SubmitFormAsync(sheet, "form[data-request]", fields);
    }

    private static async Task<Page> OpenIncomingAsync(Browser browser, string from = "anna", string? manufacturer = null)
    {
        var row = RequestRows(await browser.GetAsync("/requests"), "[data-to-you]")
            .First(row => Text(row, "[data-other]") == from
                && (manufacturer is null || Text(row, "[data-filament-name]")!.StartsWith(manufacturer + " ", StringComparison.Ordinal)));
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
