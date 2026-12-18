using System.Net;
using AngleSharp.Dom;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

/// <summary>The sheet a tap on a filament opens: remaining amount, edit, duplicate and delete.</summary>
public class FilamentSheetTests
{
    private const string Black = "#1a1a1a";

    [Fact]
    public async Task A_tap_on_a_filament_opens_a_sheet_to_set_the_remaining_amount()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser);

        var sheet = await OpenSheetAsync(browser, inventory);

        var slider = sheet.Document.QuerySelector("[data-sheet] input[type=range]")!;
        Assert.Equal(("0", "1000", "50", "1000"),
            (slider.GetAttribute("min"), slider.GetAttribute("max"), slider.GetAttribute("step"), slider.GetAttribute("value")));
        Assert.Equal("1000", Value(sheet, "form[data-set-remaining]", "Remaining.Grams"));
        Assert.Equal("Restmenge speichern", sheet.Text("form[data-set-remaining] button"));
        Assert.Equal("verbraucht in g", sheet.Text("form[data-consume] label"));
        Assert.Equal("Abziehen", sheet.Text("form[data-consume] button"));
        Assert.Equal("Bestand", sheet.Text("nav[data-tabs] a[aria-current=page]"));

        var saved = await browser.SubmitFormAsync(sheet, "form[data-set-remaining]", ("Remaining.Grams", "650"));

        Assert.Equal("/inventory", saved.Url.AbsolutePath);
        var row = Assert.Single(Rows(saved));
        Assert.Equal("650 g von 1.000 g", Text(row, "[data-amount]"));
        Assert.Null(row.QuerySelector("[data-unopened]"));
        Assert.Null(saved.Document.QuerySelector("[data-sheet]"));
    }

    [Fact]
    public async Task Saving_the_remaining_amount_unchanged_leaves_the_filament_unopened()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser);

        var saved = await browser.SubmitFormAsync(await OpenSheetAsync(browser, inventory), "form[data-set-remaining]", ("Remaining.Grams", "1.000"));

        Assert.Equal("ungeöffnet", Text(Assert.Single(Rows(saved)), "[data-unopened]"));
    }

    [Fact]
    public async Task What_was_used_is_subtracted_from_the_remaining_amount()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser, ("Input.Unopened", "false"), ("Input.RemainingGrams", "800"));

        var saved = await browser.SubmitFormAsync(await OpenSheetAsync(browser, inventory), "form[data-consume]", ("Consumption.Grams", "125"));

        Assert.Equal("/inventory", saved.Url.AbsolutePath);
        Assert.Equal("675 g von 1.000 g", Text(Assert.Single(Rows(saved)), "[data-amount]"));
    }

    [Fact]
    public async Task Subtracting_from_an_unopened_filament_opens_it()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser);

        var saved = await browser.SubmitFormAsync(await OpenSheetAsync(browser, inventory), "form[data-consume]", ("Consumption.Grams", "100"));

        Assert.Null(Assert.Single(Rows(saved)).QuerySelector("[data-unopened]"));
    }

    [Theory]
    [InlineData("form[data-set-remaining]", "Remaining.Grams", "1001", "Gib die Restmenge in ganzen Gramm an, von 0 bis 1.000.")]
    [InlineData("form[data-set-remaining]", "Remaining.Grams", "-5", "Gib die Restmenge in ganzen Gramm an, von 0 bis 1.000.")]
    [InlineData("form[data-set-remaining]", "Remaining.Grams", "viel", "Gib die Restmenge in ganzen Gramm an, von 0 bis 1.000.")]
    [InlineData("form[data-consume]", "Consumption.Grams", "0", "Gib die verbrauchte Menge in ganzen Gramm an, mindestens 1.")]
    [InlineData("form[data-consume]", "Consumption.Grams", "", "Gib die verbrauchte Menge in ganzen Gramm an, mindestens 1.")]
    public async Task An_amount_outside_the_bounds_is_refused_and_nothing_changes(string form, string field, string value, string message)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser);

        var refused = await browser.SubmitFormAsync(await OpenSheetAsync(browser, inventory), form, (field, value));

        Assert.Equal([message], refused.Document.QuerySelectorAll(".validation-message").Select(text => text.TextContent.Trim()));
        Assert.NotNull(refused.Document.QuerySelector("[data-sheet]"));
        var row = Assert.Single(Rows(await browser.GetAsync("/inventory")));
        Assert.Equal("1.000 g von 1.000 g", Text(row, "[data-amount]"));
        Assert.NotNull(row.QuerySelector("[data-unopened]"));
    }

    [Fact]
    public async Task Subtracting_more_than_is_left_never_goes_below_nothing()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser, ("Input.Unopened", "false"), ("Input.RemainingGrams", "80"));

        await browser.SubmitFormAsync(await OpenSheetAsync(browser, inventory), "form[data-consume]", ("Consumption.Grams", "200"));

        Assert.Equal("0 g von 1.000 g", Text(Assert.Single(Rows(await browser.GetAsync("/inventory"))), "[data-amount]"));
    }

    [Theory]
    [InlineData("form[data-set-remaining]", "Remaining.Grams", "0")]
    [InlineData("form[data-consume]", "Consumption.Grams", "1.000")]
    public async Task A_filament_that_falls_to_nothing_may_be_deleted(string form, string field, string value)
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser);

        var question = await browser.SubmitFormAsync(await OpenSheetAsync(browser, inventory), form, (field, value));

        Assert.Equal("Filament aufgebraucht, löschen?", question.Text("[data-sheet] [data-question]"));
        Assert.Equal("Löschen", question.Text("[data-sheet] form[data-delete] button"));
        Assert.Equal("Behalten", question.Text("[data-sheet] [data-keep]"));

        var deleted = await browser.SubmitFormAsync(question, "form[data-delete]");

        Assert.Equal("/inventory", deleted.Url.AbsolutePath);
        Assert.Equal("Du hast noch kein Filament angelegt.", deleted.Text("[data-empty]"));
    }

    [Fact]
    public async Task An_edit_down_to_nothing_asks_too()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser);

        var question = await browser.SubmitFormAsync(await OpenEditFormAsync(browser, inventory), "form",
            ("Input.Unopened", "false"), ("Input.RemainingGrams", "0"));

        Assert.Equal("Filament aufgebraucht, löschen?", question.Text("[data-sheet] [data-question]"));
    }

    [Fact]
    public async Task Only_a_filament_with_nothing_left_is_called_used_up()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser, ("Input.Unopened", "false"), ("Input.RemainingGrams", "650"));

        var sheet = await browser.GetAsync("/" + Rows(inventory)[0].GetAttribute("href") + "?ask=used-up");

        Assert.Null(sheet.Document.QuerySelector("[data-question]"));
        Assert.Equal("650 g von 1.000 g · 65 %", sheet.Text("[data-sheet-amount]"));
    }

    [Fact]
    public async Task A_filament_kept_after_falling_to_nothing_stays_with_nothing_left()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser);
        var question = await browser.SubmitFormAsync(await OpenSheetAsync(browser, inventory), "form[data-set-remaining]", ("Remaining.Grams", "0"));

        var kept = await browser.GetAsync("/" + question.Document.QuerySelector("[data-keep]")!.GetAttribute("href"));

        Assert.Equal("/inventory", kept.Url.AbsolutePath);
        var row = Assert.Single(Rows(kept));
        Assert.Equal("0 g von 1.000 g", Text(row, "[data-amount]"));
        Assert.Null(row.QuerySelector("[data-unopened]"));
        Assert.Equal("1 Filament · 0 g", kept.Text("[data-summary]"));
    }

    [Fact]
    public async Task A_filament_can_be_deleted_after_a_question()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddSomeFilamentAsync(browser, ("Input.Material", "PETG"));
        var inventory = await AddSomeFilamentAsync(browser, ("Input.Material", "PLA"));
        var sheet = await OpenSheetAsync(browser, inventory, row: 1);
        Assert.Equal("PLA", sheet.Text("[data-sheet] [data-sheet-material]"));

        var question = await browser.GetAsync("/" + sheet.Document.QuerySelector("[data-sheet] a[data-delete]")!.GetAttribute("href"));

        Assert.Equal("Filament löschen?", question.Text("[data-sheet] [data-question]"));
        Assert.Equal("Abbrechen", question.Text("[data-sheet] [data-keep]"));
        Assert.Equal(sheet.Url, (await browser.GetAsync("/" + question.Document.QuerySelector("[data-keep]")!.GetAttribute("href"))).Url);
        Assert.Equal(2, Rows(await browser.GetAsync("/inventory")).Length);

        var deleted = await browser.SubmitFormAsync(question, "form[data-delete]");

        Assert.Equal("/inventory", deleted.Url.AbsolutePath);
        Assert.Equal(["PETG"], Rows(deleted).Select(row => Text(row, "[data-material]")));
    }

    [Fact]
    public async Task Duplicating_makes_a_further_filament_with_the_same_details()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser,
            ("Input.ProductName", "Galaxy"), ("Input.Diameter", "2.85"), ("Input.NominalWeightGrams", "750"),
            ("Input.Unopened", "false"), ("Input.RemainingGrams", "300"), ("Input.Note", "leicht feucht"));

        var duplicated = await browser.SubmitFormAsync(await OpenSheetAsync(browser, inventory), "form[data-duplicate]");

        Assert.Equal("/inventory", duplicated.Url.AbsolutePath);
        var rows = Rows(duplicated);
        Assert.Equal(2, rows.Length);
        Assert.Equal(rows[0].TextContent, rows[1].TextContent);
        Assert.Equal("300 g von 750 g", Text(rows[1], "[data-amount]"));
        Assert.NotEqual(rows[0].GetAttribute("href"), rows[1].GetAttribute("href"));
        var copy = await OpenEditFormAsync(browser, duplicated, row: 1);
        Assert.Equal(
            ["Prusament", "PLA", "Galaxy", "Schwarz", "2.85", "750", "300", "leicht feucht"],
            new[]
            {
                "Input.Manufacturer", "Input.Material", "Input.ProductName", "Input.ColorName",
                "Input.Diameter", "Input.NominalWeightGrams", "Input.RemainingGrams", "Input.Note",
            }.Select(name => FieldValue(copy, name)));
    }

    [Fact]
    public async Task Editing_leads_to_the_form_without_a_count_where_every_detail_can_be_changed()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser, ("Input.ProductName", "Basic"), ("Input.Note", "alt"));

        var form = await OpenEditFormAsync(browser, inventory);

        Assert.Equal("Filament bearbeiten", form.Text("h1"));
        Assert.Null(form.Document.QuerySelector("[name='Input.Count']"));
        Assert.Equal(["Speichern"], form.Document.QuerySelectorAll("form button").Select(button => button.TextContent.Trim()));
        Assert.Equal(Black, form.Document.QuerySelector("[name='Input.Color'][checked]")!.GetAttribute("value"));
        Assert.Equal("1000", FieldValue(form, "Input.NominalWeightGrams"));
        Assert.NotNull(form.Document.QuerySelector("[data-unopened][checked]"));

        var saved = await browser.SubmitFormAsync(form, "form",
            ("Input.Manufacturer", "eSun"), ("Input.Material", "PETG"), ("Input.ProductName", ""),
            ("Input.ColorName", "Nachtblau"), ("Input.Color", "custom"), ("Input.CustomColorValue", "#102040"),
            ("Input.Diameter", ""), ("Input.NominalWeightGrams", "750"),
            ("Input.Unopened", "false"), ("Input.RemainingGrams", "500"), ("Input.Note", "neu"));

        Assert.Equal("/inventory", saved.Url.AbsolutePath);
        var row = Assert.Single(Rows(saved));
        Assert.Equal(
            ["eSun", "PETG", null, "Nachtblau", "500 g von 750 g", null],
            new[] { "[data-manufacturer]", "[data-material]", "[data-product-name]", "[data-color-name]", "[data-amount]", "[data-unopened]" }
                .Select(selector => Text(row, selector)));
        Assert.Contains("#102040", row.QuerySelector("[data-color-value]")!.GetAttribute("style"));

        var again = await OpenEditFormAsync(browser, saved);
        Assert.Equal("custom", again.Document.QuerySelector("[name='Input.Color'][checked]")!.GetAttribute("value"));
        Assert.Equal("#102040", FieldValue(again, "Input.CustomColorValue"));
        Assert.Equal(["", "neu", "500"], new[] { "Input.Diameter", "Input.Note", "Input.RemainingGrams" }.Select(name => FieldValue(again, name)));
        Assert.Null(again.Document.QuerySelector("[data-unopened][checked]"));
    }

    [Fact]
    public async Task An_edit_that_breaks_the_rules_is_refused_and_changes_nothing()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        var inventory = await AddSomeFilamentAsync(browser, ("Input.Unopened", "false"), ("Input.RemainingGrams", "600"));

        var refused = await browser.SubmitFormAsync(await OpenEditFormAsync(browser, inventory), "form",
            ("Input.Manufacturer", " "), ("Input.NominalWeightGrams", "500"));

        Assert.Equal("Filament bearbeiten", refused.Text("h1"));
        Assert.Equal(
            ["Gib den Hersteller ein.", "Gib die Restmenge in ganzen Gramm an, von 0 bis zum Nenngewicht."],
            refused.Document.QuerySelectorAll(".validation-message").Select(message => message.TextContent.Trim()));
        var row = Assert.Single(Rows(await browser.GetAsync("/inventory")));
        Assert.Equal(("Prusament", "600 g von 1.000 g"), (Text(row, "[data-manufacturer]"), Text(row, "[data-amount]")));
    }

    [Fact]
    public async Task Another_users_filament_cannot_be_opened_changed_or_deleted()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        var annas = await AddSomeFilamentAsync(anna);
        var sheetPath = "/" + Rows(annas)[0].GetAttribute("href");

        Assert.Equal(HttpStatusCode.NotFound, (await ben.GetAsync(sheetPath)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await ben.GetAsync(sheetPath + "/edit")).Status);

        // Ben's own form, sent to the address of Anna's filament.
        await AddSomeFilamentAsync(ben);
        var bensSheet = await OpenSheetAsync(ben, await ben.GetAsync("/inventory"));
        foreach (var (form, fields) in new (string, (string, string)[])[]
        {
            ("form[data-set-remaining]", [("Remaining.Grams", "10")]),
            ("form[data-consume]", [("Consumption.Grams", "10")]),
            ("form[data-duplicate]", []),
        })
        {
            AssertRefused(await SubmitToAsync(ben, bensSheet, form, sheetPath, fields));
        }

        var bensQuestion = await ben.GetAsync("/" + bensSheet.Document.QuerySelector("a[data-delete]")!.GetAttribute("href"));
        AssertRefused(await SubmitToAsync(ben, bensQuestion, "form[data-delete]", sheetPath, []));
        AssertRefused(await SubmitToAsync(ben, await OpenEditFormAsync(ben, await ben.GetAsync("/inventory")), "form", sheetPath + "/edit", [("Input.Manufacturer", "Ben")]));

        var row = Assert.Single(Rows(await anna.GetAsync("/inventory")));
        Assert.Equal("1.000 g von 1.000 g", Text(row, "[data-amount]"));
        Assert.Equal("Prusament", Text(row, "[data-manufacturer]"));
        Assert.Single(Rows(await ben.GetAsync("/inventory")));
    }

    /// <summary>
    /// The address names no filament of this user: the page says it does not exist, or, for a form
    /// sent to it, that no such form is there. Either way nothing happens.
    /// </summary>
    private static void AssertRefused(Page page) =>
        Assert.Contains(page.Status, new[] { HttpStatusCode.NotFound, HttpStatusCode.BadRequest });

    /// <summary>Submits a form found on one page to another address, as someone does who changes the address by hand.</summary>
    private static async Task<Page> SubmitToAsync(Browser browser, Page page, string form, string path, (string, string)[] fields)
    {
        page.Document.QuerySelector(form)!.SetAttribute("action", path);
        return await browser.SubmitFormAsync(page, form, fields);
    }

    private static async Task<Page> OpenEditFormAsync(Browser browser, Page inventory, int row = 0) =>
        await browser.GetAsync("/" + (await OpenSheetAsync(browser, inventory, row)).Document.QuerySelector("[data-sheet] a[data-edit]")!.GetAttribute("href"));

    private static async Task<Page> OpenSheetAsync(Browser browser, Page inventory, int row = 0) =>
        await browser.GetAsync(Rows(inventory)[row].GetAttribute("href")!.Insert(0, "/"));

    /// <summary>A filament that needs no further thought, with the given fields changed; returns the inventory.</summary>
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

    private static IHtmlCollection<IElement> Rows(Page page) => page.Document.QuerySelectorAll("[data-filament]");

    private static string? Text(IElement element, string selector) => element.QuerySelector(selector)?.TextContent.Trim();

    private static string? FieldValue(Page page, string name) => page.Document.QuerySelector($"[name='{name}']") switch
    {
        AngleSharp.Html.Dom.IHtmlInputElement input => input.Value,
        AngleSharp.Html.Dom.IHtmlSelectElement select => select.Value,
        AngleSharp.Html.Dom.IHtmlTextAreaElement textArea => textArea.Value,
        _ => null,
    };

    private static string? Value(Page page, string form, string name) =>
        (page.Document.QuerySelector($"{form} [name='{name}']") as AngleSharp.Html.Dom.IHtmlInputElement)?.Value;
}
