using AngleSharp.Dom;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class CircleSearchTests
{
    [Fact]
    public async Task The_search_stands_on_top_of_the_circle_and_its_hits_replace_the_friends()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Material", "PETG"), ("Input.ColorName", "Feuerrot"), ("Input.Color", "#d62828"));

        var circle = await anna.GetAsync("/circle");
        var search = circle.Document.QuerySelector("form[data-search]");
        Assert.NotNull(search);
        Assert.Equal("get", search.GetAttribute("method"));
        Assert.Null(circle.Document.QuerySelector("[data-hit]"));
        Assert.Single(Friends(circle));

        var found = await anna.SubmitFormAsync(circle, "form[data-search]", ("q", "petg"));

        Assert.Empty(Friends(found));
        Assert.Equal("Kreis", found.Text("nav[data-tabs] a[aria-current=page]"));
        var hit = Assert.Single(Hits(found));
        Assert.EndsWith("PETG· bei ben", Text(hit, "[data-heading]"));
        Assert.Equal("bei ben", Text(hit, "[data-owner]"));
        Assert.Equal("petg", found.Document.QuerySelector("form[data-search] input[name=q]")?.GetAttribute("value"));
    }

    [Fact]
    public async Task The_search_compares_the_text_with_manufacturer_material_product_name_and_colour_name()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"),
            ("Input.ProductName", "Galaxy"), ("Input.ColorName", "Orange"), ("Input.Color", "#f77f00"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"), ("Input.Material", "PLA+"),
            ("Input.ColorName", "Feuerrot"), ("Input.Color", "#d62828"));
        await AddSomeFilamentAsync(carla, ("Input.Manufacturer", "Extrudr"), ("Input.Material", "PETG"),
            ("Input.ColorName", "Himmelblau"), ("Input.Color", "#1d5fd1"));

        Assert.Equal(["Prusament · ben"], await SearchAsync(anna, "prusa"));
        Assert.Equal(["Extrudr · carla", "Prusament · ben"], await SearchAsync(anna, "PETG"));
        Assert.Equal(["Prusament · ben"], await SearchAsync(anna, "galax"));
        Assert.Equal(["eSun · ben"], await SearchAsync(anna, "feuer"));
        Assert.Equal(["Extrudr · carla"], await SearchAsync(anna, "petg himmel"));
        Assert.Empty(await SearchAsync(anna, "petg feuer"));
    }

    [Fact]
    public async Task A_palette_colour_name_also_finds_filaments_whose_colour_value_lies_nearest_to_it()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"),
            ("Input.ColorName", "Galaxy Black"), ("Input.Color", "custom"), ("Input.CustomColorValue", "#2b2b30"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "eSun"), ("Input.Material", "PLA"),
            ("Input.ColorName", "Jet Black"), ("Input.Color", "custom"), ("Input.CustomColorValue", "#000000"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Extrudr"), ("Input.Material", "PETG"),
            ("Input.ColorName", "Anthracite"), ("Input.Color", "custom"), ("Input.CustomColorValue", "#7a7a7a"));

        Assert.Equal(["eSun · ben", "Prusament · ben"], await SearchAsync(anna, "schwarz"));
        Assert.Equal(["Prusament · ben"], await SearchAsync(anna, "Schwarzes PETG"));
        Assert.Equal(["Extrudr · ben"], await SearchAsync(anna, "grau"));
    }

    [Fact]
    public async Task Only_what_the_rule_lets_the_searcher_see_is_found_and_never_their_own()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(anna, ("Input.Manufacturer", "Eigenes"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Sichtbar"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Geheim"), ("Input.Hidden", "true"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Leer"), ("Input.Unopened", "false"), ("Input.RemainingGrams", "0"));

        Assert.Equal(["Sichtbar · ben"], await SearchAsync(anna, "pla"));
        Assert.Equal(["Eigenes · anna"], await SearchAsync(ben, "pla"));
        Assert.Empty(await SearchAsync(anna, "geheim"));
        Assert.Empty(await SearchAsync(anna, "leer"));
    }

    [Fact]
    public async Task Someone_taken_out_finds_nothing_of_the_owner_until_taken_back_in()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var carla = await instance.SignUpAsync(TestUser.Named("carla"));
        await AddSomeFilamentAsync(anna, ("Input.Manufacturer", "Annas"));
        await AddSomeFilamentAsync(ben, ("Input.Manufacturer", "Bens"));
        await AddSomeFilamentAsync(carla, ("Input.Manufacturer", "Carlas"));

        await SwitchSharingAsync(ben, "carla");

        Assert.Equal(["Annas · anna"], await SearchAsync(carla, "pla"));
        Assert.Empty(await SearchAsync(carla, "bens"));
        Assert.Equal(["Bens · ben"], await SearchAsync(anna, "bens"));
        Assert.Equal(["Annas · anna", "Carlas · carla"], await SearchAsync(ben, "pla"));

        await SwitchSharingAsync(ben, "carla");

        Assert.Equal(["Annas · anna", "Bens · ben"], await SearchAsync(carla, "pla"));
    }

    [Fact]
    public async Task A_search_without_hits_says_so()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);

        var found = await anna.GetAsync("/circle?q=nylon");

        Assert.Empty(Hits(found));
        Assert.Empty(Friends(found));
        Assert.Equal("Kein Treffer.", found.Text("[data-no-hits]"));
    }

    [Fact]
    public async Task An_empty_search_shows_the_friends_again()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await instance.SignUpAsync(TestUser.Ben);

        var circle = await anna.GetAsync("/circle?q=++");

        Assert.Single(Friends(circle));
        Assert.Null(circle.Document.QuerySelector("[data-no-hits]"));
    }

    /// <summary>Turns the switch of the friend on the page of the own sharing.</summary>
    private static async Task SwitchSharingAsync(Browser browser, string userName)
    {
        var page = await browser.GetAsync("/sharing");
        var button = page.Document.QuerySelectorAll("[data-sharing-friend]")
            .Single(friend => friend.QuerySelector("[data-user-name]")?.TextContent.Trim() == userName)
            .QuerySelector("button[role=switch]")!;
        await browser.SubmitFormAsync(page, "form[data-sharing]", (button.GetAttribute("name")!, button.GetAttribute("value")!));
    }

    /// <returns>Each hit as "manufacturer · owner".</returns>
    private static async Task<IReadOnlyList<string>> SearchAsync(Browser browser, string text)
    {
        var found = await browser.SubmitFormAsync(await browser.GetAsync("/circle"), "form[data-search]", ("q", text));
        return [.. Hits(found).Select(hit => $"{Text(hit, "[data-manufacturer]")} · {Text(hit, "[data-owner]")!.Replace("bei ", "")}")];
    }

    private static IHtmlCollection<IElement> Friends(Page page) => page.Document.QuerySelectorAll("a[data-friend]");

    private static IHtmlCollection<IElement> Hits(Page page) => page.Document.QuerySelectorAll("[data-hit]");

    private static string? Text(IElement element, string selector) =>
        element.QuerySelector(selector)?.TextContent.Trim().ReplaceLineEndings(" ") is { } text
            ? string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            : null;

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
