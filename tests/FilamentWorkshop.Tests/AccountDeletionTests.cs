using System.Net;
using AngleSharp.Dom;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>
/// "Konto löschen": a user deletes their own account, or the operator deletes it; the user leaves the circle at once.
/// </summary>
public class AccountDeletionTests
{
    private static readonly TestUser Carla = TestUser.Named("carla");

    [Fact]
    public async Task A_user_deletes_their_own_account_after_a_question_and_is_signed_out_everywhere()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var phone = await instance.SignUpAsync(TestUser.Ben);
        var laptop = instance.NewBrowser();
        await laptop.SignInAsync(TestUser.Ben);

        var account = await phone.GetAsync("/account");
        var question = await phone.GetAsync("/" + account.Document.QuerySelector("a[data-delete-account]")!.GetAttribute("href"));
        Assert.Equal("Konto löschen?", question.Text("[data-question]"));
        Assert.Equal("account", question.Document.QuerySelector("[data-delete-question] a[data-cancel]")!.GetAttribute("href"));

        var deleted = await phone.SubmitFormAsync(question, "form[data-delete-account]");

        Assert.Equal("/login", deleted.Url.AbsolutePath);
        Assert.Equal("Dein Konto ist gelöscht.", deleted.Text("[role=status]"));
        Assert.Equal("/login", (await phone.GetAsync("/inventory")).Url.AbsolutePath);
        Assert.Equal("/login", (await laptop.GetAsync("/inventory")).Url.AbsolutePath);
        Assert.Equal("E-Mail-Adresse oder Passwort stimmen nicht.", (await instance.NewBrowser().SignInAsync(TestUser.Ben)).Text("[role=alert]"));
        Assert.Equal(["anna"], UserNames(await anna.GetAsync("/operator/accounts")));
    }

    [Fact]
    public async Task Only_the_question_deletes_the_account_and_cancelling_leaves_it()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var account = await ben.GetAsync("/account");
        Assert.Null(account.Document.QuerySelector("form[data-delete-account]"));
        var question = await ben.GetAsync("/" + account.Document.QuerySelector("a[data-delete-account]")!.GetAttribute("href"));
        await ben.GetAsync("/" + question.Document.QuerySelector("a[data-cancel]")!.GetAttribute("href"));

        Assert.Equal("Du bist als ben angemeldet.", await ben.AccountLineAsync());
    }

    [Fact]
    public async Task The_operator_deletes_another_account_from_the_list_of_accounts_after_a_question()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await instance.SignUpAsync(Carla);

        var list = await anna.GetAsync("/operator/accounts");
        var question = await anna.GetAsync("/" + RowOf(list, "ben").QuerySelector("a[data-delete-account]")!.GetAttribute("href"));
        Assert.Equal("Konto von ben löschen?", question.Text("[data-question]"));
        var deleted = await anna.SubmitFormAsync(question, "form[data-delete-account]");

        Assert.Equal("Das Konto von ben ist gelöscht.", deleted.Text("[role=status]"));
        Assert.Equal(["anna", "carla"], UserNames(deleted));
        Assert.Equal("/login", (await ben.GetAsync("/inventory")).Url.AbsolutePath);
    }

    [Fact]
    public async Task An_account_the_operator_deletes_has_the_same_consequences_for_a_remaining_friend()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(Carla);
        await AddSomeFilamentAsync(ben);
        await RequestAsync(carla, "ben", ("Request.Message", "Brauche ich für ein Gehäuse"));
        var outgoing = await carla.GetAsync("/" + RequestRows(await carla.GetAsync("/requests"), "[data-from-you]").Single().GetAttribute("href"));
        var reported = instance.Pushes.Events.Count;

        var list = await anna.GetAsync("/operator/accounts");
        await anna.SubmitFormAsync(await anna.GetAsync("/" + RowOf(list, "ben").QuerySelector("a[data-delete-account]")!.GetAttribute("href")), "form[data-delete-account]");

        Assert.DoesNotContain("ben", FriendNames(await carla.GetAsync("/circle")));
        Assert.Equal("1", UnreadCount(await carla.GetAsync("/requests")));
        var lapsed = await carla.GetAsync(outgoing.Url.AbsolutePath);
        Assert.Equal(("hinfällig", "gelöschter Nutzer"), (lapsed.Text("[data-state]"), lapsed.Text("[data-other]")));
        Assert.Equal("Brauche ich für ein Gehäuse", lapsed.Text("[data-message]"));
        Assert.Equal(RequestState.Lapsed, Assert.Single(instance.Pushes.Events.Skip(reported)).State);
    }

    [Fact]
    public async Task The_operator_cannot_delete_their_own_account_while_they_are_operator()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);

        var account = await anna.GetAsync("/account");
        Assert.Null(account.Document.QuerySelector("a[data-delete-account]"));
        Assert.Equal(
            "Als Betreiber kannst du dein Konto nicht löschen. Übertrage die Betreiberrolle zuerst per Befehl im Container.",
            account.Text("[data-operator-cannot-delete]"));
        Assert.Null(RowOf(await anna.GetAsync("/operator/accounts"), "anna").QuerySelector("a[data-delete-account]"));

        // Neither question offers it, even when asked for by hand.
        var own = await anna.GetAsync("/account?ask=delete");
        Assert.Null(own.Document.QuerySelector("form[data-delete-account]"));
        var annaId = await OwnIdAsync(anna);
        var fromList = await anna.GetAsync($"/operator/accounts?delete={annaId}");
        Assert.Null(fromList.Document.QuerySelector("form[data-delete-account]"));

        // Nor does a form sent without a page offering it.
        var token = own.Document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        var refusedOwn = await anna.PostAsync("/account", ("_handler", "delete-account"), ("__RequestVerificationToken", token));
        var refusedList = await anna.PostAsync("/operator/accounts", ("_handler", "delete-account"), ("__RequestVerificationToken", token), ("Delete", annaId.ToString()));

        Assert.Equal(HttpStatusCode.Conflict, refusedOwn.Status);
        Assert.Equal(HttpStatusCode.Conflict, refusedList.Status);
        Assert.Equal("Du bist als anna angemeldet und Betreiber dieser Instanz.", await anna.AccountLineAsync());
        Assert.Equal(["anna", "ben"], UserNames(await anna.GetAsync("/operator/accounts")));
    }

    [Fact]
    public async Task Nobody_but_the_operator_can_delete_another_account()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await instance.SignUpAsync(Carla);
        var carlaId = await FriendIdAsync(ben, "carla");

        var own = await ben.GetAsync("/account");
        var token = own.Document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        var refused = await ben.PostAsync("/operator/accounts", ("_handler", "delete-account"), ("__RequestVerificationToken", token), ("Delete", carlaId.ToString()));

        Assert.Equal(HttpStatusCode.NotFound, refused.Status);
        Assert.Equal(["anna", "ben", "carla"], UserNames(await anna.GetAsync("/operator/accounts")));
    }

    [Fact]
    public async Task A_deleted_user_vanishes_from_the_circle_with_their_inventory()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(Carla);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        var benId = await FriendIdAsync(carla, "ben");
        var filamentPath = Rows(await OpenFriendAsync(carla, "ben")).Single().GetAttribute("href")!;

        await DeleteOwnAccountAsync(ben);

        Assert.DoesNotContain("ben", FriendNames(await carla.GetAsync("/circle")));
        Assert.Equal(HttpStatusCode.NotFound, (await carla.GetAsync($"/circle/{benId}")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await carla.GetAsync("/" + filamentPath)).Status);
        Assert.DoesNotContain("ben", (await anna.GetAsync("/sharing")).Document.QuerySelectorAll("[data-sharing-friend] [data-user-name]").Select(name => name.TextContent.Trim()));

        // Someone new may take the name and the e-mail address, and starts with an empty inventory.
        var again = await instance.SignUpAsync(TestUser.Ben);
        Assert.Empty(Rows(await again.GetAsync("/inventory")));
    }

    [Fact]
    public async Task Running_requests_of_a_deleted_user_lapse_unread_for_the_remaining_side_without_naming_anybody()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(Carla);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        await AddSomeFilamentAsync(carla, ("Input.Manufacturer", "eSun"));
        await AddSomeFilamentAsync(carla, ("Input.Manufacturer", "Polymaker"));

        // From Carla to Ben, open; from Ben to Carla, one accepted and one handed over; from Anna to Carla, untouched.
        await RequestAsync(carla, "ben");
        await RequestAsync(ben, "carla", filament: 0);
        await RequestAsync(ben, "carla", filament: 1);
        var accepted = await carla.SubmitFormAsync(await OpenIncomingAsync(carla, "ben", "eSun"), "form[data-answer]", ("Answer.Action", "accept"));
        await carla.SubmitFormAsync(await OpenIncomingAsync(carla, "ben", "Polymaker"), "form[data-answer]", ("Answer.Action", "accept"));
        await carla.SubmitFormAsync(accepted, "form[data-hand-over]");
        await RequestAsync(anna, "carla");
        foreach (var page in RequestRows(await carla.GetAsync("/requests"), "[data-request]"))
        {
            await carla.GetAsync("/" + page.GetAttribute("href"));
        }

        Assert.Null(UnreadCount(await carla.GetAsync("/requests")));
        var carlaId = await FriendIdAsync(anna, "carla");
        var reported = instance.Pushes.Events.Count;

        await DeleteOwnAccountAsync(ben);

        var list = await carla.GetAsync("/requests");
        Assert.Equal("3", UnreadCount(list));
        Assert.All(
            RequestRows(list, "[data-request]").Where(row => Text(row, "[data-other]") != "anna"),
            row =>
            {
                Assert.Equal("hinfällig", Text(row, "[data-state]"));
                Assert.Equal("gelöschter Nutzer", Text(row, "[data-other]"));
                Assert.True(row.HasAttribute("data-unread"));
            });
        Assert.Equal("offen", Text(RequestRows(list, "[data-to-you]").Single(row => Text(row, "[data-other]") == "anna"), "[data-state]"));

        // Carla's filament lent to Ben is no longer lent.
        Assert.Null((await carla.GetAsync("/inventory")).Document.QuerySelector("[data-lent]"));

        var lapses = instance.Pushes.Events.Skip(reported).ToList();
        Assert.Equal(3, lapses.Count);
        Assert.All(lapses, lapse =>
        {
            Assert.Equal((RequestState.Lapsed, (string?)null, carlaId), (lapse.State, lapse.UserName, lapse.RecipientId));
        });
    }

    [Fact]
    public async Task A_closed_request_of_a_deleted_user_shows_gelöschter_Nutzer_without_their_message_and_keeps_the_filament()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(Carla);
        await AddSomeFilamentAsync(carla, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ColorName", "Galaxy Black"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"), ("Input.Material", "PLA"), ("Input.ColorName", "Weiß"));

        // Ben asked Carla with a message, which she declined with a reply.
        var made = await RequestAsync(ben, "carla", ("Request.Grams", "200"), ("Request.Message", "Für ein Gehäuse"));
        await carla.SubmitFormAsync(await OpenIncomingAsync(carla, "ben"), "form[data-answer]", ("Answer.Action", "decline"), ("Answer.Reply", "Brauche ich selbst"));

        // Carla asked Ben with a message, which he declined with a reply.
        await RequestAsync(carla, "ben", ("Request.Message", "Hast du Weiß übrig?"));
        await ben.SubmitFormAsync(await OpenIncomingAsync(ben, "carla"), "form[data-answer]", ("Answer.Action", "decline"), ("Answer.Reply", "Leider nicht"));

        await DeleteOwnAccountAsync(ben);

        var list = await carla.GetAsync("/requests");
        var incoming = Assert.Single(RequestRows(list, "[data-to-you]"));
        var outgoing = Assert.Single(RequestRows(list, "[data-from-you]"));
        Assert.Equal(("gelöschter Nutzer", "abgelehnt"), (Text(incoming, "[data-other]"), Text(incoming, "[data-state]")));
        Assert.Equal(("gelöschter Nutzer", "abgelehnt"), (Text(outgoing, "[data-other]"), Text(outgoing, "[data-state]")));

        var asOwner = await carla.GetAsync("/" + incoming.GetAttribute("href"));
        Assert.Equal("gelöschter Nutzer", asOwner.Text("[data-other]"));
        Assert.Equal("Prusament PETG", asOwner.Text("[data-filament-name]"));
        Assert.Equal("Galaxy Black", asOwner.Text("[data-color-name]"));
        Assert.Equal("200 g", asOwner.Text("[data-grams]"));
        Assert.Null(asOwner.Document.QuerySelector("[data-message]"));
        Assert.Equal("Brauche ich selbst", asOwner.Text("[data-reply]"));
        Assert.NotNull(asOwner.Document.QuerySelector("form[data-remove]"));

        var asRequester = await carla.GetAsync("/" + outgoing.GetAttribute("href"));
        Assert.Equal("gelöschter Nutzer", asRequester.Text("[data-other]"));
        Assert.Equal("eSun PLA", asRequester.Text("[data-filament-name]"));
        Assert.Equal("Hast du Weiß übrig?", asRequester.Text("[data-message]"));
        Assert.Null(asRequester.Document.QuerySelector("[data-reply]"));

        // Nothing of Ben is left in the request: not even its own address answers him once he is back under the same name.
        var again = await instance.SignUpAsync(TestUser.Ben);
        Assert.Equal(HttpStatusCode.NotFound, (await again.GetAsync(made.Url.AbsolutePath)).Status);
        Assert.Empty(RequestRows(await again.GetAsync("/requests"), "[data-request]"));
        Assert.Equal(["gelöschter Nutzer", "gelöschter Nutzer"], RequestRows(await carla.GetAsync("/requests"), "[data-request]").Select(row => Text(row, "[data-other]")));
    }

    [Fact]
    public async Task Deleting_an_account_logs_only_its_internal_id()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var benId = await FriendIdAsync(anna, "ben");

        await DeleteOwnAccountAsync(ben);

        Assert.Contains(instance.Log.Lines, line => line.Contains("Deleted account", StringComparison.Ordinal) && line.Contains(benId.ToString(), StringComparison.Ordinal));
        Assert.DoesNotContain(instance.Log.Lines, line => line.Contains("ben@example.org", StringComparison.Ordinal));
    }

    private static async Task DeleteOwnAccountAsync(Browser browser) =>
        await browser.SubmitFormAsync(await browser.GetAsync("/account?ask=delete"), "form[data-delete-account]");

    private static async Task<Guid> OwnIdAsync(Browser operatorBrowser)
    {
        var list = await operatorBrowser.GetAsync("/operator/accounts");
        var name = (await operatorBrowser.AccountLineAsync())!.Split(' ')[3];
        return Guid.Parse(RowOf(list, name).GetAttribute("data-account-id")!);
    }

    private static IElement RowOf(Page list, string userName) =>
        list.Document.QuerySelectorAll("[data-account-row]").Single(row => row.QuerySelector("[data-user-name]")!.TextContent.Trim() == userName);

    private static string[] UserNames(Page list) =>
        [.. list.Document.QuerySelectorAll("[data-account-row] [data-user-name]").Select(name => name.TextContent.Trim())];

    private static string[] FriendNames(Page circle) =>
        [.. circle.Document.QuerySelectorAll("a[data-friend]").Select(link => link.TextContent.Trim())];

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

    private static async Task<Page> OpenIncomingAsync(Browser browser, string from, string? manufacturer = null)
    {
        var row = RequestRows(await browser.GetAsync("/requests"), "[data-to-you]")
            .First(row => Text(row, "[data-other]") == from
                && (manufacturer is null || Text(row, "[data-filament-name]")!.StartsWith(manufacturer + " ", StringComparison.Ordinal)));
        return await browser.GetAsync("/" + row.GetAttribute("href"));
    }

    private static IElement[] Rows(Page page) => [.. page.Document.QuerySelectorAll("[data-filament]")];

    private static IElement[] RequestRows(Page page, string section) =>
        section == "[data-request]"
            ? [.. page.Document.QuerySelectorAll("[data-request]")]
            : [.. page.Document.QuerySelectorAll(section).SelectMany(found => found.QuerySelectorAll("[data-request]"))];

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
