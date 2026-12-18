using AngleSharp.Dom;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class InventoryTests
{
    private const string Black = "#1a1a1a";

    [Fact]
    public async Task A_new_filament_appears_in_the_inventory_unopened_and_full()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await browser.GetAsync("/inventory");
        Assert.Equal("Du hast noch kein Filament angelegt.", inventory.Text("[data-empty]"));
        Assert.Equal("+ Filament", inventory.Text("a[href='inventory/new']"));

        var saved = await AddFilamentAsync(browser,
            ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ProductName", "Galaxy"),
            ("Input.ColorName", "Galaxy Black"), ("Input.Color", Black));

        Assert.Equal("/inventory", saved.Url.AbsolutePath);
        var row = Assert.Single(Rows(saved));
        Assert.Equal("Prusament", Text(row, "[data-manufacturer]"));
        Assert.Equal("PETG", Text(row, "[data-material]"));
        Assert.Equal("Galaxy", Text(row, "[data-product-name]"));
        Assert.Equal("Galaxy Black", Text(row, "[data-color-name]"));
        Assert.Equal("1.000 g von 1.000 g", Text(row, "[data-amount]"));
        Assert.Equal("ungeöffnet", Text(row, "[data-unopened]"));
        Assert.Contains(Black, row.QuerySelector("[data-color-value]")!.GetAttribute("style"));
        Assert.Equal("100", row.QuerySelector("[role=progressbar]")!.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public async Task The_form_asks_for_every_detail_and_starts_with_the_usual_values()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var form = await browser.GetAsync("/inventory/new/details");

        Assert.Equal(
            ["Hersteller", "Material", "Produktbezeichnung (freiwillig)", "Farbname", "Durchmesser (freiwillig)", "Nenngewicht in g", "Anzahl", "ungeöffnet", "Restmenge in g", "vor Freunden verbergen", "Notiz (freiwillig, für Freunde sichtbar)"],
            form.Document.QuerySelectorAll("form label[for]").Select(label => label.TextContent.Trim()));
        Assert.Equal("Farbwert", form.Text("form legend"));
        Assert.Equal("1.75", Value(form, "Input.Diameter"));
        Assert.Equal("1000", Value(form, "Input.NominalWeightGrams"));
        Assert.Equal("1", Value(form, "Input.Count"));
        Assert.NotNull(form.Document.QuerySelector("[name='Input.Unopened'][checked]"));
        Assert.NotNull(form.Document.QuerySelector("[data-remaining-field][hidden]"));
        Assert.NotNull(form.Document.QuerySelector("[data-several-hint][hidden]"));
        Assert.Equal(["Speichern", "Speichern und weiteres anlegen"], form.Document.QuerySelectorAll("form button").Select(button => button.TextContent.Trim()));
    }

    [Fact]
    public async Task The_colour_value_comes_from_the_palette_which_suggests_a_colour_name()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var form = await browser.GetAsync("/inventory/new/details");

        var palette = form.Document.QuerySelectorAll(".palette input[type=radio][name='Input.Color']");
        Assert.True(palette.Length >= 10);
        Assert.Empty(form.Document.QuerySelectorAll("[name='Input.Color'][checked]"));
        var black = Assert.Single(palette, color => color.GetAttribute("value") == Black);
        Assert.Equal("Schwarz", black.GetAttribute("data-color-name"));
        Assert.Contains(Black, black.ParentElement!.QuerySelector(".swatch")!.GetAttribute("style"));
        Assert.Equal("eigener Ton", form.Document.QuerySelector("[name='Input.Color'][value=custom]")!.ParentElement!.TextContent.Trim());
        Assert.NotNull(form.Document.QuerySelector("script[src^='filament-form']"));
    }

    [Fact]
    public async Task A_tone_of_ones_own_serves_as_colour_value_too()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var saved = await AddSomeFilamentAsync(browser, ("Input.Color", "custom"), ("Input.CustomColorValue", "#AB12EF"));

        Assert.Contains("#ab12ef", Assert.Single(Rows(saved)).QuerySelector("[data-color-value]")!.GetAttribute("style"));
    }

    [Fact]
    public async Task Missing_details_are_named_in_German_and_nothing_is_saved()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var form = await AddFilamentAsync(browser, ("Input.ProductName", "Galaxy"), ("Input.NominalWeightGrams", ""), ("Input.Count", "viele"));

        Assert.Equal("/inventory/new/details", form.Url.AbsolutePath);
        Assert.Equal(
            [
                "Gib den Hersteller ein.",
                "Gib das Material ein.",
                "Wähle einen Farbwert.",
                "Gib einen Farbnamen ein.",
                "Gib das Nenngewicht in ganzen Gramm an, von 1 bis 50.000.",
                "Gib eine Anzahl von 1 bis 50 an.",
            ],
            Messages(form));
        Assert.Equal("Galaxy", Value(form, "Input.ProductName"));
        Assert.Empty(Rows(await browser.GetAsync("/inventory")));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("50.001")]
    [InlineData("750,5")]
    [InlineData("-5")]
    [InlineData("1.5")]
    [InlineData("1.0000")]
    public async Task The_nominal_weight_is_a_whole_number_of_grams_within_bounds(string nominalWeight)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var form = await AddSomeFilamentAsync(browser, ("Input.NominalWeightGrams", nominalWeight));

        Assert.Equal(["Gib das Nenngewicht in ganzen Gramm an, von 1 bis 50.000."], Messages(form));
    }

    [Fact]
    public async Task A_tone_of_ones_own_that_is_not_sent_is_no_colour_value()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var form = await browser.GetAsync("/inventory/new/details");
        form.Document.QuerySelector("[name='Input.CustomColorValue']")!.Remove();

        var refused = await browser.SubmitFormAsync(form, "form",
            ("Input.Manufacturer", "Prusament"), ("Input.Material", "PLA"), ("Input.ColorName", "Grau"), ("Input.Color", "custom"));

        Assert.Equal(["Wähle einen Farbwert."], Messages(refused));
        Assert.Empty(Rows(await browser.GetAsync("/inventory")));
    }

    [Theory]
    [InlineData("5", "1")]
    [InlineData("0", "0")]
    [InlineData("994", "99")]
    [InlineData("996", "100")]
    public async Task The_bar_shows_a_sliver_for_any_remaining_amount_above_nothing(string remaining, string percent)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var saved = await AddSomeFilamentAsync(browser, ("Input.Unopened", "false"), ("Input.RemainingGrams", remaining));

        var bar = Assert.Single(Rows(saved)).QuerySelector("[role=progressbar]")!;
        Assert.Equal(percent, bar.GetAttribute("aria-valuenow"));
        Assert.Contains($"width: {percent}%", bar.FirstElementChild!.GetAttribute("style"));
    }

    [Theory]
    [InlineData("Input.RemainingGrams", "halb", "Gib die Restmenge in ganzen Gramm an, von 0 bis zum Nenngewicht.")]
    [InlineData("Input.Diameter", "dick", "Wähle 1,75 mm oder 2,85 mm.")]
    public async Task What_cannot_be_read_is_refused_even_where_the_form_would_not_ask(string field, string value, string message)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var refused = await AddSomeFilamentAsync(browser, (field, value));

        Assert.Equal([message], Messages(refused));
        Assert.Null(refused.Document.QuerySelector("[data-remaining-field][hidden] .validation-message"));
        Assert.Empty(Rows(await browser.GetAsync("/inventory")));
    }

    [Theory]
    [InlineData("2.85")]
    [InlineData("")]
    public async Task The_diameter_may_be_the_wider_one_or_left_open(string diameter)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var saved = await AddSomeFilamentAsync(browser, ("Input.Diameter", diameter));

        Assert.Single(Rows(saved));
    }

    [Fact]
    public async Task A_request_past_the_form_with_another_diameter_or_an_overlong_text_is_refused()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var form = await AddSomeFilamentAsync(browser, ("Input.Diameter", "3"), ("Input.Material", new string('x', 101)));

        Assert.Equal(["Eine der Angaben ist zu lang.", "Wähle 1,75 mm oder 2,85 mm."], Messages(form));
        Assert.Empty(Rows(await browser.GetAsync("/inventory")));
    }

    [Fact]
    public async Task An_empty_filter_shows_the_whole_inventory()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddSomeFilamentAsync(browser);

        Assert.Single(Rows(await browser.GetAsync("/inventory?material=")));
    }

    [Fact]
    public async Task Numbers_are_read_and_shown_the_German_way()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync(acceptLanguage: "en-US");

        var saved = await AddSomeFilamentAsync(browser,
            ("Input.NominalWeightGrams", "2.500"), ("Input.Unopened", "false"), ("Input.RemainingGrams", "1.250"));

        var row = Assert.Single(Rows(saved));
        Assert.Equal("1.250 g von 2.500 g", Text(row, "[data-amount]"));
        Assert.Equal("50", row.QuerySelector("[role=progressbar]")!.GetAttribute("aria-valuenow"));
        Assert.Null(row.QuerySelector("[data-unopened]"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1001")]
    [InlineData("-1")]
    [InlineData("halb")]
    public async Task An_opened_filament_needs_a_remaining_amount_between_nothing_and_the_nominal_weight(string remaining)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var form = await AddSomeFilamentAsync(browser, ("Input.Unopened", "false"), ("Input.RemainingGrams", remaining));

        Assert.Equal(["Gib die Restmenge in ganzen Gramm an, von 0 bis zum Nenngewicht."], Messages(form));
        Assert.Null(form.Document.QuerySelector("[name='Input.Unopened'][checked]"));
        Assert.Null(form.Document.QuerySelector("[data-remaining-field][hidden]"));
        Assert.Null(form.Document.QuerySelector("[name='Input.RemainingGrams'][disabled]"));
    }

    [Theory]
    [InlineData("0", "0 g von 1.000 g")]
    [InlineData("1000", "1.000 g von 1.000 g")]
    public async Task An_opened_filament_may_be_empty_or_full(string remaining, string amount)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var saved = await AddSomeFilamentAsync(browser, ("Input.Unopened", "false"), ("Input.RemainingGrams", remaining));

        var row = Assert.Single(Rows(saved));
        Assert.Equal(amount, Text(row, "[data-amount]"));
        Assert.Null(row.QuerySelector("[data-unopened]"));
    }

    [Fact]
    public async Task A_count_above_one_makes_that_many_separate_filaments_all_unopened_and_full()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var saved = await AddSomeFilamentAsync(browser, ("Input.Count", "4"), ("Input.NominalWeightGrams", "750"));

        var rows = Rows(saved);
        Assert.Equal(4, rows.Length);
        Assert.All(rows, row =>
        {
            Assert.Equal("750 g von 750 g", Text(row, "[data-amount]"));
            Assert.Equal("ungeöffnet", Text(row, "[data-unopened]"));
        });
    }

    [Theory]
    [InlineData("false", "")]
    [InlineData("false", "400")]
    [InlineData("true", "400")]
    public async Task A_count_above_one_with_anything_but_unopened_and_full_is_refused(string unopened, string remaining)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var form = await AddSomeFilamentAsync(browser,
            ("Input.Count", "4"), ("Input.Unopened", unopened), ("Input.RemainingGrams", remaining));

        Assert.Equal(["Mehrere Filamente auf einmal legst du nur ungeöffnet und mit voller Restmenge an."], Messages(form));
        Assert.Empty(Rows(await browser.GetAsync("/inventory")));

        // The form now shows what holds for several: unopened is fixed, the remaining amount is gone, a sentence says why.
        Assert.Equal("true", form.Document.QuerySelector("[name='Input.Unopened'][checked]")!.GetAttribute("aria-disabled"));
        Assert.NotNull(form.Document.QuerySelector("[data-remaining-field][hidden]"));
        Assert.NotNull(form.Document.QuerySelector("[name='Input.RemainingGrams'][disabled]"));
        Assert.Null(form.Document.QuerySelector("[data-several-hint][hidden]"));
        Assert.Equal(
            "Bei einer Anzahl über 1 entstehen nur ungeöffnete Filamente mit voller Restmenge. Ein angebrochenes passt du danach in der Liste einzeln an.",
            form.Text("[data-several-hint]"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("51")]
    public async Task The_count_stays_within_bounds(string count)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var form = await AddSomeFilamentAsync(browser, ("Input.Count", count));

        Assert.Equal(["Gib eine Anzahl von 1 bis 50 an."], Messages(form));
        Assert.Empty(Rows(await browser.GetAsync("/inventory")));
    }

    [Fact]
    public async Task Saving_and_adding_another_leads_back_to_the_search_and_then_to_an_empty_form()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var search = await AddSomeFilamentAsync(browser, ("Input.Count", "2"), ("Input.Note", "aus dem Sammelkauf"), ("Input.Then", "another"));

        Assert.Equal("/inventory/new", search.Url.AbsolutePath);
        Assert.Equal("2 Filamente sind gespeichert.", search.Text("[data-saved]"));
        var form = await browser.GetAsync(search.Document.QuerySelector("a[data-without-suggestion]")!.GetAttribute("href")!);
        Assert.Equal("", Value(form, "Input.Manufacturer"));
        Assert.Equal("", Value(form, "Input.Note"));
        Assert.Equal("1", Value(form, "Input.Count"));
        Assert.Equal(2, Rows(await browser.GetAsync("/inventory")).Length);
    }

    [Fact]
    public async Task What_was_saved_before_is_said_only_right_after_saving()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var search = await AddSomeFilamentAsync(browser, ("Input.Then", "another"));
        Assert.Equal("Das Filament ist gespeichert.", search.Text("[data-saved]"));

        var refused = await browser.SubmitFormAsync(await browser.GetAsync("/inventory/new/details"), "form");

        Assert.Null(refused.Text("[data-saved]"));
        Assert.Contains("Gib den Hersteller ein.", Messages(refused));
        Assert.Null((await browser.GetAsync("/inventory/new")).Text("[data-saved]"));
        Assert.Null((await browser.GetAsync("/inventory/new?saved=viele")).Text("[data-saved]"));
    }

    [Fact]
    public async Task The_list_is_ordered_by_manufacturer_whatever_the_case()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddSomeFilamentAsync(browser, ("Input.Manufacturer", "Prusament"));
        await AddSomeFilamentAsync(browser, ("Input.Manufacturer", "eSun"));

        var inventory = await AddSomeFilamentAsync(browser, ("Input.Manufacturer", "Bambu Lab"));

        Assert.Equal(["Bambu Lab", "eSun", "Prusament"], Rows(inventory).Select(row => Text(row, "[data-manufacturer]")));
    }

    [Fact]
    public async Task Count_and_total_amount_stand_above_the_list_and_like_filaments_stay_separate()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddSomeFilamentAsync(browser, ("Input.Count", "2"));
        await AddSomeFilamentAsync(browser, ("Input.Unopened", "false"), ("Input.RemainingGrams", "350"));

        var inventory = await AddSomeFilamentAsync(browser, ("Input.Material", "PETG"), ("Input.NominalWeightGrams", "750"));

        Assert.Equal("4 Filamente · 3.100 g", inventory.Text("[data-summary]"));
        Assert.Equal(
            ["750 g von 750 g", "1.000 g von 1.000 g", "1.000 g von 1.000 g", "350 g von 1.000 g"],
            Rows(inventory).Select(row => Text(row, "[data-amount]")));
    }

    [Fact]
    public async Task A_single_filament_is_counted_in_the_singular()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var inventory = await AddSomeFilamentAsync(browser);

        Assert.Equal("1 Filament · 1.000 g", inventory.Text("[data-summary]"));
    }

    [Fact]
    public async Task Filter_chips_narrow_the_list_to_one_material()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddSomeFilamentAsync(browser, ("Input.Material", "PLA"), ("Input.Count", "2"));
        await AddSomeFilamentAsync(browser, ("Input.Material", "PETG"), ("Input.NominalWeightGrams", "750"));
        var inventory = await AddSomeFilamentAsync(browser, ("Input.Material", "ASA & ABS"));

        var chips = inventory.Document.QuerySelectorAll("[data-filters] a");
        Assert.Equal(["Alle", "ASA & ABS", "PETG", "PLA"], chips.Select(chip => chip.TextContent.Trim()));
        Assert.Equal("Alle", inventory.Text("[data-filters] a[aria-current=true]"));

        var petg = await browser.GetAsync("/" + chips[2].GetAttribute("href"));

        Assert.Equal(["PETG"], Rows(petg).Select(row => Text(row, "[data-material]")));
        Assert.Equal("1 Filament · 750 g", petg.Text("[data-summary]"));
        Assert.Equal("PETG", petg.Text("[data-filters] a[aria-current=true]"));
        Assert.Equal(4, petg.Document.QuerySelectorAll("[data-filters] a").Length);

        var asa = await browser.GetAsync("/" + chips[1].GetAttribute("href"));

        Assert.Equal(["ASA & ABS"], Rows(asa).Select(row => Text(row, "[data-material]")));
        Assert.Equal(4, Rows(await browser.GetAsync("/" + chips[0].GetAttribute("href"))).Length);
    }

    [Fact]
    public async Task One_material_in_several_spellings_gets_one_chip_that_lists_them_all()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddSomeFilamentAsync(browser, ("Input.Material", "pla"), ("Input.Manufacturer", "Anycubic"));
        await AddSomeFilamentAsync(browser, ("Input.Material", "PLA"), ("Input.Manufacturer", "Bambu Lab"), ("Input.Count", "2"));
        await AddSomeFilamentAsync(browser, ("Input.Material", "Petg"), ("Input.Manufacturer", "Creality"));
        var inventory = await AddSomeFilamentAsync(browser, ("Input.Material", "PETG"), ("Input.Manufacturer", "Das Filament"));

        // The most frequent spelling names the chip; where two are as frequent, the one that sorts first.
        var chips = inventory.Document.QuerySelectorAll("[data-filters] a");
        Assert.Equal(["Alle", "PETG", "PLA"], chips.Select(chip => chip.TextContent.Trim()));

        var pla = await browser.GetAsync("/" + chips[2].GetAttribute("href"));

        Assert.Equal(["pla", "PLA", "PLA"], Rows(pla).Select(row => Text(row, "[data-material]")));
        Assert.Equal("3 Filamente · 3.000 g", pla.Text("[data-summary]"));
        Assert.Equal("PLA", pla.Text("[data-filters] a[aria-current=true]"));

        var typedByHand = await browser.GetAsync("/inventory?material=petG");

        Assert.Equal(["Petg", "PETG"], Rows(typedByHand).Select(row => Text(row, "[data-material]")));
        Assert.Equal("PETG", typedByHand.Text("[data-filters] a[aria-current=true]"));
    }

    [Fact]
    public async Task An_unopened_filament_that_is_not_full_is_refused()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var refused = await AddSomeFilamentAsync(browser, ("Input.Unopened", "true"), ("Input.RemainingGrams", "400"));

        Assert.Equal(["Ein ungeöffnetes Filament hat die volle Restmenge."], Messages(refused));
        Assert.Null(refused.Document.QuerySelector("[data-remaining-field][hidden]"));
        Assert.Empty(Rows(await browser.GetAsync("/inventory")));

        var saved = await AddSomeFilamentAsync(browser, ("Input.Unopened", "true"), ("Input.RemainingGrams", "1000"));

        Assert.Equal("ungeöffnet", Text(Assert.Single(Rows(saved)), "[data-unopened]"));
    }

    [Fact]
    public async Task A_user_sees_and_fills_only_their_own_inventory()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddSomeFilamentAsync(anna, ("Input.Material", "PETG"), ("Input.Count", "2"));

        var bens = await AddSomeFilamentAsync(ben, ("Input.Material", "TPU"));

        Assert.Equal(["TPU"], Rows(bens).Select(row => Text(row, "[data-material]")));
        Assert.Equal(["Alle", "TPU"], bens.Document.QuerySelectorAll("[data-filters] a").Select(chip => chip.TextContent.Trim()));
        Assert.Empty(Rows(await ben.GetAsync("/inventory?material=PETG")));
        var annas = await anna.GetAsync("/inventory");
        Assert.Equal(["PETG", "PETG"], Rows(annas).Select(row => Text(row, "[data-material]")));
        Assert.Equal("2 Filamente · 2.000 g", annas.Text("[data-summary]"));
    }

    [Theory]
    [InlineData("/inventory")]
    [InlineData("/inventory/new")]
    [InlineData("/inventory/new/details")]
    [InlineData("/catalog")]
    [InlineData("/inventory/0b8f2a4e-5d1c-4b7a-9e3f-1a2b3c4d5e6f")]
    [InlineData("/inventory/0b8f2a4e-5d1c-4b7a-9e3f-1a2b3c4d5e6f/edit")]
    public async Task The_inventory_asks_for_a_sign_in(string path)
    {
        await using var instance = TestInstance.Start();

        Assert.Equal("/login", (await instance.NewBrowser().GetAsync(path)).Url.AbsolutePath);
    }

    private static async Task<Page> AddFilamentAsync(Browser browser, params (string Name, string Value)[] fields) =>
        await browser.SubmitFormAsync(await browser.GetAsync("/inventory/new/details"), "form", fields);

    /// <summary>A filament that needs no further thought, with the given fields changed.</summary>
    private static Task<Page> AddSomeFilamentAsync(Browser browser, params (string Name, string Value)[] fields) =>
        AddFilamentAsync(browser,
        [
            .. new[]
            {
                ("Input.Manufacturer", "Prusament"), ("Input.Material", "PLA"),
                ("Input.ColorName", "Schwarz"), ("Input.Color", Black),
            }.Where(given => fields.All(field => field.Name != given.Item1)),
            .. fields,
        ]);

    private static IHtmlCollection<IElement> Rows(Page page) => page.Document.QuerySelectorAll("[data-filament]");

    private static string? Text(IElement element, string selector) => element.QuerySelector(selector)?.TextContent.Trim();

    private static string[] Messages(Page page) =>
        [.. page.Document.QuerySelectorAll(".validation-message, [role=alert]").Select(message => message.TextContent.Trim())];

    /// <summary>What the field of that name holds on the page.</summary>
    private static string? Value(Page page, string name) => page.Document.QuerySelector($"[name='{name}']") switch
    {
        AngleSharp.Html.Dom.IHtmlInputElement input => input.Value,
        AngleSharp.Html.Dom.IHtmlSelectElement select => select.Value,
        AngleSharp.Html.Dom.IHtmlTextAreaElement textArea => textArea.Value,
        _ => null,
    };
}
