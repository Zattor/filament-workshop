using System.Text.Json.Nodes;
using AngleSharp.Dom;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>Adding a filament starts with a search that suggests details from the own inventory and from the catalogue.</summary>
public class CatalogSuggestionTests
{
    private const string Black = "#1a1a1a";

    [Fact]
    public async Task The_catalogue_snapshot_is_imported_at_the_start_and_suggests_colour_variants()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var search = await browser.GetAsync("/inventory/new?q=galaxy");

        // "Galaxy Broken" has no proper colour value in the snapshot and is left out.
        var hit = Assert.Single(CatalogHits(search));
        Assert.Equal("Prusament", Text(hit, "[data-manufacturer]"));
        Assert.Equal("PLA", Text(hit, "[data-material]"));
        Assert.Equal("Prusament PLA Galaxy", Text(hit, "[data-product-name]"));
        Assert.Equal("Galaxy Black", Text(hit, "[data-color-name]"));
        Assert.Contains("#3d3e3d", hit.QuerySelector("[data-color-value]")!.GetAttribute("style"));
    }

    [Fact]
    public async Task A_newer_snapshot_shipped_with_a_new_version_replaces_the_catalogue_and_the_same_one_is_not_imported_again()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        Assert.Contains(instance.Log.Lines, line => line.StartsWith("Imported the catalogue snapshot"));

        await instance.RestartAsync();
        Assert.DoesNotContain(instance.Log.Lines, line => line.StartsWith("Imported the catalogue snapshot"));
        Assert.Single(CatalogHits(await browser.GetAsync("/inventory/new?q=galaxy")));

        var newer = JsonNode.Parse(await File.ReadAllTextAsync(TestInstance.TestCatalogSnapshot))!;
        newer["version"] = "test-2";
        newer["variants"]![1]!["name"] = "Galaxy Purple";
        instance.CatalogSnapshot = Path.Combine(instance.DataDirectory, "newer.json");
        await File.WriteAllTextAsync(instance.CatalogSnapshot, newer.ToJsonString());
        await instance.RestartAsync();

        Assert.Equal(["Galaxy Purple"], CatalogHits(await browser.GetAsync("/inventory/new?q=galaxy")).Select(hit => Text(hit, "[data-color-name]")));
        Assert.Single(CatalogHits(await browser.GetAsync("/inventory/new?q=jet")));
    }

    [Fact]
    public async Task Hits_from_the_own_inventory_stand_above_those_from_the_catalogue_and_alike_ones_appear_once()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddFilamentAsync(browser, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PLA"),
            ("Input.ColorName", "Schwarz"), ("Input.Color", Black), ("Input.Count", "2"));
        await AddFilamentAsync(browser, ("Input.Manufacturer", "eSun"), ("Input.Material", "PLA"),
            ("Input.ColorName", "Weiß"), ("Input.Color", "#ffffff"));

        var search = await browser.GetAsync("/inventory/new?q=prusament%20pla");

        Assert.Equal(["Aus deinem Bestand", "Aus dem Katalog"], search.Document.QuerySelectorAll("section h2").Select(heading => heading.TextContent.Trim()));
        var own = Assert.Single(OwnHits(search));
        Assert.Equal("Schwarz", Text(own, "[data-color-name]"));
        Assert.Contains("duplizieren", own.TextContent);
        Assert.Equal(["Galaxy Black"], CatalogHits(search).Select(hit => Text(hit, "[data-color-name]")));
    }

    [Fact]
    public async Task The_search_shows_variants_the_catalogue_lists_as_no_longer_available()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var search = await browser.GetAsync("/inventory/new?q=SAKURA");

        var hit = Assert.Single(CatalogHits(search));
        Assert.Equal("Polymaker", Text(hit, "[data-manufacturer]"));
        Assert.Equal("nicht mehr lieferbar", Text(hit, "[data-discontinued]"));
    }

    [Fact]
    public async Task Adding_without_a_suggestion_is_always_offered_and_takes_over_the_search_text()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var empty = await browser.GetAsync("/inventory/new");
        var nothingFound = await browser.GetAsync("/inventory/new?q=Sunlu%20Silk");

        Assert.Empty(empty.Document.QuerySelectorAll("[data-hit]"));
        Assert.Equal("Ohne Vorschlag anlegen", empty.Text("a[data-without-suggestion]"));
        Assert.Empty(nothingFound.Document.QuerySelectorAll("[data-hit]"));
        var form = await browser.GetAsync(nothingFound.Document.QuerySelector("a[data-without-suggestion]")!.GetAttribute("href")!);
        Assert.Equal("/inventory/new/details", form.Url.AbsolutePath);
        Assert.Equal("Sunlu Silk", Value(form, "Input.Manufacturer"));
        Assert.Equal("", Value(form, "Input.ColorName"));
    }

    [Fact]
    public async Task A_suggestion_from_the_catalogue_fills_the_form_and_keeps_its_colour_value()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var form = await OpenHitAsync(browser, await browser.GetAsync("/inventory/new?q=jet%20black"));

        Assert.Equal("/inventory/new/details", form.Url.AbsolutePath);
        Assert.Equal(
            ["Prusament", "PETG", "Prusament PETG", "Jet Black", "custom", "#2b2b2b"],
            new[] { "Input.Manufacturer", "Input.Material", "Input.ProductName", "Input.ColorName", "Input.Color", "Input.CustomColorValue" }
                .Select(name => name == "Input.Color" ? CheckedValue(form, name) : Value(form, name)));
        Assert.Equal("inventory/new", form.Document.QuerySelector("a[data-back]")!.GetAttribute("href"));
    }

    [Fact]
    public async Task A_product_name_that_only_repeats_the_material_is_left_empty()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var search = await browser.GetAsync("/inventory/new?q=signal");

        var form = await OpenHitAsync(browser, search);

        Assert.Null(Text(Assert.Single(CatalogHits(search)), "[data-product-name]"));
        Assert.Equal(("ASA", ""), (Value(form, "Input.Material"), Value(form, "Input.ProductName")));
    }

    [Fact]
    public async Task The_sizes_of_the_variant_appear_as_chips_that_supply_nominal_weight_and_diameter()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var form = await OpenHitAsync(browser, await browser.GetAsync("/inventory/new?q=jet%20black"));

        // A refill of the same weight is the same size; a diameter no filament can have is left out.
        Assert.Equal(["1.000 g · 1,75 mm", "2.000 g · 1,75 mm", "750 g · 2,85 mm"], Chips(form).Select(chip => chip.TextContent.Trim()));
        Assert.Equal("1.000 g · 1,75 mm", form.Text("[data-sizes] a[aria-current]"));

        var chosen = await browser.GetAsync(Chips(form)[2].GetAttribute("href")!);

        Assert.Equal(("750", "2.85"), (Value(chosen, "Input.NominalWeightGrams"), Value(chosen, "Input.Diameter")));
        Assert.Equal("750 g · 2,85 mm", chosen.Text("[data-sizes] a[aria-current]"));
        Assert.Equal(("750", "2.85"), (Chips(form)[2].GetAttribute("data-size-weight"), Chips(form)[2].GetAttribute("data-size-diameter")));
        Assert.Equal("Jet Black", Value(chosen, "Input.ColorName"));
    }

    [Fact]
    public async Task Every_detail_of_a_suggestion_can_be_changed_before_saving()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var form = await OpenHitAsync(browser, await browser.GetAsync("/inventory/new?q=jet%20black"));

        var saved = await browser.SubmitFormAsync(form, "form[data-filament-form]",
            ("Input.ProductName", "PETG Jet"), ("Input.ColorName", "Tiefschwarz"), ("Input.NominalWeightGrams", "2000"));

        Assert.Equal("/inventory", saved.Url.AbsolutePath);
        var row = Assert.Single(saved.Document.QuerySelectorAll("[data-filament]"));
        Assert.Equal(["Prusament", "PETG", "PETG Jet", "Tiefschwarz", "2.000 g von 2.000 g"],
            new[] { "[data-manufacturer]", "[data-material]", "[data-product-name]", "[data-color-name]", "[data-amount]" }.Select(selector => Text(row, selector)));
        Assert.Contains("#2b2b2b", row.QuerySelector("[data-color-value]")!.GetAttribute("style"));
    }

    [Fact]
    public async Task The_catalogue_id_is_kept_out_of_sight_and_outlasts_editing()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var form = await OpenHitAsync(browser, await browser.GetAsync("/inventory/new?q=jet%20black"));
        Assert.Equal("hidden", form.Document.QuerySelector("[name='Input.CatalogId']")!.GetAttribute("type"));
        var inventory = await browser.SubmitFormAsync(form, "form[data-filament-form]");

        var edit = await browser.GetAsync(inventory.Document.QuerySelector("[data-filament]")!.GetAttribute("href") + "/edit");
        Assert.DoesNotContain("v-petg-jet-black", edit.Document.DocumentElement.OuterHtml);
        Assert.DoesNotContain("v-petg-jet-black", inventory.Document.DocumentElement.OuterHtml);
        await browser.SubmitFormAsync(edit, "form[data-filament-form]", ("Input.Manufacturer", "Prusa"), ("Input.ColorName", "Schwarz"));

        // Duplicating from the search copies every detail, the reference to the catalogue included.
        var duplicate = await OpenHitAsync(browser, await browser.GetAsync("/inventory/new?q=prusa%20schwarz"));
        Assert.Equal(["Prusa", "Schwarz", "v-petg-jet-black"],
            new[] { "Input.Manufacturer", "Input.ColorName", "Input.CatalogId" }.Select(name => Value(duplicate, name)));
        Assert.Equal(3, Chips(duplicate).Length);
    }

    [Fact]
    public async Task A_hit_from_the_own_inventory_duplicates_the_filament()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddFilamentAsync(browser, ("Input.Manufacturer", "eSun"), ("Input.Material", "PLA+"), ("Input.ProductName", "Silk"),
            ("Input.ColorName", "Kupfer"), ("Input.Color", "custom"), ("Input.CustomColorValue", "#b87333"),
            ("Input.Diameter", "2.85"), ("Input.NominalWeightGrams", "750"), ("Input.Note", "glänzt"));

        var form = await OpenHitAsync(browser, await browser.GetAsync("/inventory/new?q=kupfer"));
        var saved = await browser.SubmitFormAsync(form, "form[data-filament-form]");

        var rows = saved.Document.QuerySelectorAll("[data-filament]");
        Assert.Equal(2, rows.Length);
        Assert.Equal(rows[0].TextContent, rows[1].TextContent);
        Assert.Equal(["2.85", "750", "glänzt", ""], new[] { "Input.Diameter", "Input.NominalWeightGrams", "Input.Note", "Input.CatalogId" }.Select(name => Value(form, name)));
        Assert.Empty(Chips(form));
    }

    [Fact]
    public async Task Manufacturer_and_material_offer_spellings_from_the_catalogue_and_the_own_inventory_without_a_fixed_list()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddFilamentAsync(browser, ("Input.Manufacturer", "eSun"), ("Input.Material", "pla"), ("Input.ColorName", "Rot"), ("Input.Color", "#d62828"));

        var form = await browser.GetAsync("/inventory/new/details");

        Assert.Equal(["eSun", "Polymaker", "Prusament"], Options(form, "Input.Manufacturer"));
        Assert.Equal(["ASA", "PETG", "pla"], Options(form, "Input.Material"));
        var saved = await browser.SubmitFormAsync(form, "form[data-filament-form]",
            ("Input.Manufacturer", "Kaum bekannt"), ("Input.Material", "PCTG"), ("Input.ColorName", "Klar"), ("Input.Color", "#ffffff"));
        Assert.Equal("/inventory", saved.Url.AbsolutePath);
        var edit = await browser.GetAsync(saved.Document.QuerySelector("[data-filament]")!.GetAttribute("href") + "/edit");
        Assert.Contains("Kaum bekannt", Options(edit, "Input.Manufacturer"));
    }

    /// <summary>The spellings the field of that name offers while typing.</summary>
    private static string[] Options(Page page, string name)
    {
        var list = page.Document.QuerySelector($"[name='{name}']")!.GetAttribute("list")!;
        return [.. page.Document.GetElementById(list)!.QuerySelectorAll("option").Select(option => option.GetAttribute("value")!)];
    }

    [Fact]
    public async Task A_page_under_Mehr_names_the_Open_Filament_Database_as_source_and_its_licence_ships_along()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var more = await browser.GetAsync("/more");

        var info = await browser.GetAsync(more.Document.QuerySelector("a[data-catalog]")!.GetAttribute("href")!);

        Assert.Equal("Katalog", info.Text("h1"));
        Assert.Equal("https://openfilamentdatabase.org", info.Document.QuerySelector("a[data-source]")!.GetAttribute("href"));
        Assert.Equal("Open Filament Database", info.Text("a[data-source]"));
        Assert.Equal("test-1", info.Text("[data-version]"));
        var licence = await instance.NewBrowser().GetAsync(info.Document.QuerySelector("a[data-license]")!.GetAttribute("href")!);
        Assert.Equal(System.Net.HttpStatusCode.OK, licence.Status);
        Assert.StartsWith("Copyright © 2025 SimplyPrint ApS and the Open Filament Database contributors", licence.Document.Body!.TextContent.Trim());
    }

    [Fact]
    public async Task The_search_is_the_only_interactive_component_and_a_lost_connection_is_reported_in_German()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var search = await browser.GetAsync("/inventory/new");

        Assert.Single(InteractiveComponents(search));
        foreach (var path in new[] { "/inventory", "/inventory/new/details", "/more", "/catalog", "/account" })
        {
            Assert.Empty(InteractiveComponents(await browser.GetAsync(path)));
        }

        var hint = search.Document.GetElementById("components-reconnect-modal")!;
        Assert.Equal(
            [
                "Die Verbindung ist abgerissen. Die Vorschläge kommen zurück, sobald sie wieder steht.",
                "Die Verbindung kommt nicht zurück.",
            ],
            hint.QuerySelectorAll("p").Select(line => line.TextContent.Trim()));
        Assert.Equal("Seite neu laden", hint.QuerySelector("a")!.TextContent.Trim());
    }

    /// <summary>The markers Blazor leaves for each component that becomes interactive in the browser.</summary>
    private static IEnumerable<string> InteractiveComponents(Page page) =>
        page.Document.Descendants<IComment>().Select(comment => comment.Data).Where(data => data.StartsWith("Blazor:{\"type\":\"server\""));

    private static async Task<Page> OpenHitAsync(Browser browser, Page search, int hit = 0) =>
        await browser.GetAsync(search.Document.QuerySelectorAll("[data-hit]")[hit].GetAttribute("href")!);

    private static IHtmlCollection<IElement> Chips(Page page) => page.Document.QuerySelectorAll("[data-sizes] a");

    private static string? CheckedValue(Page page, string name) =>
        page.Document.QuerySelector($"[name='{name}'][checked]")?.GetAttribute("value");

    private static async Task<Page> AddFilamentAsync(Browser browser, params (string Name, string Value)[] fields) =>
        await browser.SubmitFormAsync(await browser.GetAsync("/inventory/new/details"), "form", fields);

    private static IHtmlCollection<IElement> OwnHits(Page page) => page.Document.QuerySelectorAll("[data-own-hits] [data-hit]");

    private static string? Value(Page page, string name) => page.Document.QuerySelector($"[name='{name}']") switch
    {
        AngleSharp.Html.Dom.IHtmlInputElement input => input.Value,
        AngleSharp.Html.Dom.IHtmlSelectElement select => select.Value,
        AngleSharp.Html.Dom.IHtmlTextAreaElement textArea => textArea.Value,
        _ => null,
    };

    private static IHtmlCollection<IElement> CatalogHits(Page page) => page.Document.QuerySelectorAll("[data-catalog-hits] [data-hit]");

    private static string? Text(IElement element, string selector) => element.QuerySelector(selector)?.TextContent.Trim();
}
