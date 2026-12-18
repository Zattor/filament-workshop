using System.Globalization;
using System.Text;
using FilamentWorkshop.Core;
using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Web.Components;

namespace FilamentWorkshop.Web;

/// <summary>
/// The own inventory as a CSV file, with every detail the user sees of a filament. Requests are not
/// part of it, and there is no way back in: the file is for keeping one's details outside the instance.
/// </summary>
public static class InventoryExport
{
    public const string Path = "/export/inventory.csv";

    /// <summary>
    /// Semicolons, as spreadsheet programs set to German expect them: the comma is the decimal separator there.
    /// </summary>
    private const char Separator = ';';

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>With a byte order mark, so that spreadsheet programs read the umlauts as UTF-8.</summary>
    private static readonly Encoding Utf8WithByteOrderMark = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    /// <summary>The columns in their order: the heading and how a filament fills it; null leaves the cell empty.</summary>
    private static readonly (string Heading, Func<Filament, string?> Value)[] Columns =
    [
        ("Hersteller", filament => filament.Manufacturer),
        ("Material", filament => filament.Material),
        ("Produktbezeichnung", filament => filament.ProductName),
        ("Farbname", filament => filament.ColorName),
        ("Farbwert", filament => filament.ColorValue),
        ("Durchmesser in mm", filament => filament.DiameterMillimeters?.ToString("0.00", German)),
        ("Nenngewicht in g", filament => filament.NominalWeightGrams.ToString(German)),
        ("Restmenge in g", filament => filament.RemainingGrams.ToString(German)),
        ("Restmenge in %", filament => filament.RemainingPercent.ToString(German)),
        ("Ungeöffnet", filament => filament.IsUnopened ? "ja" : "nein"),
        ("Notiz", filament => filament.Note),
    ];

    public static void MapInventoryExport(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, async (HttpContext context, InventoryService inventory, InstanceClock clock) =>
        {
            var view = await inventory.GetInventoryAsync(context.User.AccountId());
            return Results.File(
                [.. Utf8WithByteOrderMark.Preamble, .. Utf8WithByteOrderMark.GetBytes(Csv(view.Filaments))],
                "text/csv; charset=utf-8",
                $"bestand-{clock.Today:yyyy-MM-dd}.csv");
        });

    private static string Csv(IEnumerable<Filament> filaments)
    {
        var csv = new StringBuilder();
        Append(csv, Columns.Select(column => column.Heading));
        foreach (var filament in filaments)
        {
            Append(csv, Columns.Select(column => column.Value(filament)));
        }

        return csv.ToString();
    }

    /// <summary>One record, ended by CR LF as RFC 4180 asks.</summary>
    private static void Append(StringBuilder csv, IEnumerable<string?> fields)
    {
        csv.AppendJoin(Separator, fields.Select(Field));
        csv.Append("\r\n");
    }

    /// <summary>
    /// A field in quotes if it holds a separator, a quote or a line break, with its quotes doubled,
    /// so that free text never splits a row or a column.
    /// </summary>
    private static string Field(string? text) =>
        text is null ? string.Empty
        : text.IndexOfAny([Separator, '"', '\r', '\n']) >= 0 ? $"\"{text.Replace("\"", "\"\"")}\""
        : text;
}
