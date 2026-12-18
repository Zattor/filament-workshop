using System.Net;
using AngleSharp.Dom;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class CircleTests
{
    private const string Black = "#1a1a1a";

    [Fact]
    public async Task The_circle_lists_every_other_user_by_user_name_and_nothing_else()
    {
        await using var instance = TestInstance.Start();
        await instance.SignInOperatorAsync();
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        var ben = await instance.SignUpAsync(TestUser.Ben);

        var circle = await ben.GetAsync("/circle");

        Assert.Equal(HttpStatusCode.OK, circle.Status);
        Assert.Equal("Kreis", circle.Text("h1"));
        Assert.Equal(["anna", "carla"], Friends(circle).Select(friend => friend.TextContent.Trim()));
        Assert.DoesNotContain("@example.org", circle.Document.Body!.TextContent);
        Assert.Equal(["anna", "ben"], Friends(await carla.GetAsync("/circle")).Select(friend => friend.TextContent.Trim()));
    }

    [Fact]
    public async Task Someone_alone_in_the_circle_is_told_so()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();

        var circle = await anna.GetAsync("/circle");

        Assert.Empty(Friends(circle));
        Assert.Equal("Außer dir ist noch niemand im Kreis.", circle.Text("[data-empty]"));
    }

    [Fact]
    public async Task A_friends_inventory_is_a_list_of_rows_with_every_detail_but_the_catalogue_id()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben,
            ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ProductName", "Galaxy"),
            ("Input.ColorName", "Galaxy Black"), ("Input.Diameter", "2.85"), ("Input.NominalWeightGrams", "750"),
            ("Input.Unopened", "false"), ("Input.RemainingGrams", "300"), ("Input.Note", "leicht feucht"),
            ("Input.CatalogId", "v-petg-jet-black"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"));

        var inventory = await OpenFriendAsync(anna, "ben");

        Assert.Equal("ben", inventory.Text("h1"));
        Assert.Equal("circle", inventory.Document.QuerySelector("a[data-back]")?.GetAttribute("href"));
        Assert.Equal("Kreis", inventory.Text("nav[data-tabs] a[aria-current=page]"));
        Assert.Equal("2 Filamente · 1.300 g", inventory.Text("[data-summary]"));
        var rows = Rows(inventory);
        Assert.Equal(2, rows.Length);
        var row = rows[1];
        Assert.Equal(
            ["Prusament", "PETG", "Galaxy", "Galaxy Black", "2,85 mm", "300 g von 750 g", "leicht feucht", null],
            new[] { "[data-manufacturer]", "[data-material]", "[data-product-name]", "[data-color-name]", "[data-diameter]", "[data-amount]", "[data-note]", "[data-unopened]" }
                .Select(selector => Text(row, selector)));
        Assert.Contains("#1a1a1a", row.QuerySelector("[data-color-value]")!.GetAttribute("style"));
        Assert.Equal("40", row.QuerySelector("[role=progressbar]")!.GetAttribute("aria-valuenow"));
        Assert.Equal("ungeöffnet", Text(rows[0], "[data-unopened]"));
        Assert.DoesNotContain("v-petg-jet-black", inventory.Document.DocumentElement.OuterHtml);
        Assert.Empty(inventory.Document.QuerySelectorAll("[data-hidden]"));
    }

    [Fact]
    public async Task A_new_filament_is_not_hidden_and_the_form_offers_to_hide_it()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();

        var form = await anna.GetAsync("/inventory/new/details");

        var box = form.Document.QuerySelector("input[type=checkbox][name='Input.Hidden']");
        Assert.NotNull(box);
        Assert.False(box.HasAttribute("checked"));
        Assert.Equal("vor Freunden verbergen", form.Text($"label[for='{box.Id}']"));
        var saved = await AddSomeFilamentAsync(anna);
        Assert.Null(Text(Assert.Single(Rows(saved)), "[data-hidden]"));
    }

    [Fact]
    public async Task A_hidden_filament_is_marked_in_the_own_list_and_nowhere_for_friends()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        var own = await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Geheim"), ("Input.Hidden", "true"), ("Input.Count", "2"));

        var hidden = Rows(own).Where(row => Text(row, "[data-manufacturer]") == "Geheim").ToList();
        Assert.Equal(2, hidden.Count);
        Assert.All(hidden, row => Assert.Equal("verborgen", Text(row, "[data-hidden]")));
        Assert.Equal("3 Filamente · 3.000 g", own.Text("[data-summary]"));

        var seen = await OpenFriendAsync(anna, "ben");
        Assert.Equal(["Prusament"], Rows(seen).Select(row => Text(row, "[data-manufacturer]")));
        Assert.Equal("1 Filament · 1.000 g", seen.Text("[data-summary]"));
        Assert.DoesNotContain("Geheim", seen.Document.Body!.TextContent);
    }

    [Fact]
    public async Task Hiding_and_showing_again_works_by_editing()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var own = await AddSomeFilamentAsync(ben);

        var form = await ben.GetAsync(Rows(own)[0].GetAttribute("href")! + "/edit");
        Assert.False(form.Document.QuerySelector("[name='Input.Hidden']")!.HasAttribute("checked"));
        var hidden = await ben.SubmitFormAsync(form, "form", ("Input.Hidden", "true"));
        Assert.Equal("verborgen", Text(Assert.Single(Rows(hidden)), "[data-hidden]"));
        Assert.Empty(Rows(await OpenFriendAsync(anna, "ben")));

        form = await ben.GetAsync(Rows(hidden)[0].GetAttribute("href")! + "/edit");
        Assert.True(form.Document.QuerySelector("[name='Input.Hidden']")!.HasAttribute("checked"));
        form.Document.QuerySelector("[name='Input.Hidden']")!.RemoveAttribute("checked");
        var shown = await ben.SubmitFormAsync(form, "form");
        Assert.Null(Text(Assert.Single(Rows(shown)), "[data-hidden]"));
        Assert.Single(Rows(await OpenFriendAsync(anna, "ben")));
    }

    [Fact]
    public async Task A_used_up_filament_appears_nowhere_for_friends()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Leer"), ("Input.Unopened", "false"), ("Input.RemainingGrams", "0"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Unopened", "false"), ("Input.RemainingGrams", "250"));

        var seen = await OpenFriendAsync(anna, "ben");

        Assert.Equal(["Prusament"], Rows(seen).Select(row => Text(row, "[data-manufacturer]")));
        Assert.Equal("1 Filament · 250 g", seen.Text("[data-summary]"));
        Assert.DoesNotContain("Leer", seen.Document.Body!.TextContent);
    }

    [Fact]
    public async Task An_empty_inventory_says_only_that_nothing_is_shared()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(carla, ("Input.Hidden", "true"));
        await AddSomeFilamentAsync(carla, ("Input.Unopened", "false"), ("Input.RemainingGrams", "0"));

        foreach (var friend in new[] { "ben", "carla" })
        {
            var seen = await OpenFriendAsync(anna, friend);

            Assert.Equal(friend, seen.Text("h1"));
            Assert.Empty(Rows(seen));
            Assert.Null(seen.Document.QuerySelector("[data-summary]"));
            Assert.Equal("Kein Filament freigegeben.", seen.Text("[data-empty]"));
        }
    }

    [Fact]
    public async Task The_operator_sees_no_more_than_any_other_friend()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Geheim"), ("Input.Hidden", "true"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Leer"), ("Input.Unopened", "false"), ("Input.RemainingGrams", "0"));

        var byOperator = await OpenFriendAsync(anna, "ben");
        var byFriend = await OpenFriendAsync(carla, "ben");

        Assert.Equal(["Prusament"], Rows(byOperator).Select(row => Text(row, "[data-manufacturer]")));
        Assert.Equal(Inner(byFriend, "main"), Inner(byOperator, "main"));
        Assert.DoesNotContain("@example.org", (await anna.GetAsync("/circle")).Document.Body!.TextContent);
    }

    [Fact]
    public async Task The_operators_own_hidden_and_used_up_filaments_stay_out_of_sight_too()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(anna, ("Input.Manufacturer", "Prusament"));
        await AddSomeFilamentAsync(anna, ("Input.Manufacturer", "Geheim"), ("Input.Hidden", "true"));
        await AddSomeFilamentAsync(anna, ("Input.Manufacturer", "Leer"), ("Input.Unopened", "false"), ("Input.RemainingGrams", "0"));

        var seen = await OpenFriendAsync(ben, "anna");

        Assert.Equal(["Prusament"], Rows(seen).Select(row => Text(row, "[data-manufacturer]")));
        Assert.Equal("1 Filament · 1.000 g", seen.Text("[data-summary]"));
    }

    [Fact]
    public async Task A_copy_of_a_hidden_filament_is_hidden_as_well()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var own = await AddSomeFilamentAsync(anna, ("Input.Hidden", "true"));
        var sheet = await anna.GetAsync(Rows(own)[0].GetAttribute("href")!);

        var duplicated = await anna.SubmitFormAsync(sheet, "form[data-duplicate]");

        Assert.All(Rows(duplicated), row => Assert.Equal("verborgen", Text(row, "[data-hidden]")));
        Assert.Equal(2, Rows(duplicated).Length);
    }

    [Fact]
    public async Task Nobody_reaches_an_inventory_through_the_circle_that_is_not_a_friends()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var benPath = Friends(await anna.GetAsync("/circle")).Single().GetAttribute("href")!;

        Assert.Equal(HttpStatusCode.NotFound, (await ben.GetAsync("/" + benPath)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await anna.GetAsync($"/circle/{Guid.NewGuid()}")).Status);
        Assert.Equal("/login", (await instance.NewBrowser().GetAsync("/" + benPath)).Url.AbsolutePath);
    }

    private static async Task<Page> OpenFriendAsync(Browser browser, string userName)
    {
        var friend = Friends(await browser.GetAsync("/circle")).Single(link => link.TextContent.Trim() == userName);
        return await browser.GetAsync("/" + friend.GetAttribute("href"));
    }

    private static IHtmlCollection<IElement> Friends(Page page) => page.Document.QuerySelectorAll("a[data-friend]");

    private static IHtmlCollection<IElement> Rows(Page page) => page.Document.QuerySelectorAll("[data-filament]");

    private static string? Text(IElement element, string selector) => element.QuerySelector(selector)?.TextContent.Trim();

    private static string? Inner(Page page, string selector) => page.Document.QuerySelector(selector)?.InnerHtml;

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
