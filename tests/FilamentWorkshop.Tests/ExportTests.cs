using System.Net;
using System.Text;
using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class ExportTests
{
    private static readonly byte[] Utf8ByteOrderMark = [0xEF, 0xBB, 0xBF];

    [Fact]
    public async Task Mehr_offers_the_export_of_the_own_inventory_next_to_the_account()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var more = await browser.GetAsync("/more");

        var link = more.Document.QuerySelector("a[data-export]");
        Assert.NotNull(link);
        Assert.Equal("Bestand als CSV exportieren", link.TextContent.Trim());
        Assert.Equal("export/inventory.csv", link.GetAttribute("href"));
        Assert.Equal(link, more.Document.QuerySelector("a[data-own-account]")!.NextElementSibling);
    }

    [Fact]
    public async Task The_file_holds_one_row_per_filament_with_every_detail_the_user_sees()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddFilamentAsync(browser,
            ("Input.Manufacturer", "Prusament"), ("Input.Material", "PETG"), ("Input.ProductName", "Galaxy"),
            ("Input.ColorName", "Galaxy Black"), ("Input.Color", "#1a1a1a"), ("Input.Diameter", "1.75"),
            ("Input.NominalWeightGrams", "1000"), ("Input.Note", "für Ben"));
        await AddFilamentAsync(browser,
            ("Input.Manufacturer", "Extrudr"), ("Input.Material", "PLA"),
            ("Input.ColorName", "Weiß"), ("Input.Color", "#ffffff"), ("Input.Diameter", ""),
            ("Input.NominalWeightGrams", "750"), ("Input.Unopened", "false"), ("Input.RemainingGrams", "300"));

        var file = await browser.DownloadAsync("/export/inventory.csv");

        Assert.Equal(HttpStatusCode.OK, file.Status);
        Assert.Equal("text/csv; charset=utf-8", file.ContentType);
        Assert.Contains("attachment", file.ContentDisposition);
        Assert.Contains("bestand-2026-06-15.csv", file.ContentDisposition);
        Assert.Equal(
            [
                "Hersteller;Material;Produktbezeichnung;Farbname;Farbwert;Durchmesser in mm;Nenngewicht in g;Restmenge in g;Restmenge in %;Ungeöffnet;Notiz",
                "Extrudr;PLA;;Weiß;#ffffff;;750;300;40;nein;",
                "Prusament;PETG;Galaxy;Galaxy Black;#1a1a1a;1,75;1000;1000;100;ja;für Ben",
            ],
            Lines(file));
    }

    [Fact]
    public async Task Umlauts_survive_in_spreadsheets_and_separators_in_texts_keep_their_column()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();
        await AddFilamentAsync(browser,
            ("Input.Manufacturer", "Größer & Söhne"), ("Input.Material", "PLA"),
            ("Input.ColorName", "Grün; \"matt\""), ("Input.Color", "#00ff00"),
            ("Input.Note", "erste Zeile\r\nzweite Zeile, mit Komma"));

        var file = await browser.DownloadAsync("/export/inventory.csv");

        // The byte order mark tells spreadsheet programs that the file is UTF-8.
        Assert.Equal(Utf8ByteOrderMark, file.Content[..3]);
        var text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(file.Content[3..]);
        Assert.Contains("Größer & Söhne;PLA;;\"Grün; \"\"matt\"\"\";#00ff00;1,75;1000;1000;100;ja;\"erste Zeile\r\nzweite Zeile, mit Komma\"\r\n", text);
    }

    [Fact]
    public async Task Only_the_own_inventory_is_exported()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        var ben = await instance.SignUpAsync(TestUser.Ben);
        await AddFilamentAsync(anna, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PLA"), ("Input.ColorName", "Annas Rot"), ("Input.Color", "#ff0000"));
        await AddFilamentAsync(ben, ("Input.Manufacturer", "Extrudr"), ("Input.Material", "PLA"), ("Input.ColorName", "Bens Blau"), ("Input.Color", "#0000ff"));

        var annas = Lines(await anna.DownloadAsync("/export/inventory.csv"));
        var bens = Lines(await ben.DownloadAsync("/export/inventory.csv"));

        Assert.Equal(2, annas.Length);
        Assert.Contains("Annas Rot", annas[1]);
        Assert.Equal(2, bens.Length);
        Assert.Contains("Bens Blau", bens[1]);
    }

    [Fact]
    public async Task An_empty_inventory_exports_the_header_alone()
    {
        await using var instance = TestInstance.Start();
        var browser = await instance.SignInOperatorAsync();

        var file = await browser.DownloadAsync("/export/inventory.csv");

        Assert.Single(Lines(file));
    }

    [Fact]
    public async Task Without_a_sign_in_there_is_no_export()
    {
        await using var instance = TestInstance.Start();
        var anna = await instance.SignInOperatorAsync();
        await AddFilamentAsync(anna, ("Input.Manufacturer", "Prusament"), ("Input.Material", "PLA"), ("Input.ColorName", "Annas Rot"), ("Input.Color", "#ff0000"));

        var file = await instance.NewBrowser().DownloadAsync("/export/inventory.csv");

        Assert.Equal("/login", file.Url.AbsolutePath);
        Assert.DoesNotContain("Annas Rot", Encoding.UTF8.GetString(file.Content));
    }

    private static async Task AddFilamentAsync(Browser browser, params (string Name, string Value)[] fields)
    {
        var saved = await browser.SubmitFormAsync(await browser.GetAsync("/inventory/new/details"), "form", fields);
        Assert.Equal("/inventory", saved.Url.AbsolutePath);
    }

    /// <summary>The lines of the file, each ending in CR LF as CSV asks; none of these rows breaks inside a field.</summary>
    private static string[] Lines(Download file)
    {
        var text = Encoding.UTF8.GetString(file.Content[Utf8ByteOrderMark.Length..]);
        Assert.EndsWith("\r\n", text);
        return text[..^2].Split("\r\n");
    }
}
