using System.Globalization;
using System.Text;
using FilamentWorkshop.Core;
using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Core.Requests;
using FilamentWorkshop.Web.Components;

namespace FilamentWorkshop.Web;

/// <summary>
/// The own inventory as a CSV file, with every detail the user sees of a filament in the list. Requests are not
/// part of it beyond whom a filament is lent to, and there is no way back in: the file is for keeping one's details outside the instance.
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

    /// <summary>
    /// The columns in their order: the heading and how a filament, with the user name of whom it is lent to, fills it;
    /// null leaves the cell empty.
    /// </summary>
    private static readonly (string Heading, Func<Filament, string?, string?> Value)[] Columns =
    [
        ("Hersteller", (filament, _) => filament.Manufacturer),
        ("Material", (filament, _) => filament.Material),
        ("Produktbezeichnung", (filament, _) => filament.ProductName),
        ("Farbname", (filament, _) => filament.ColorName),
        ("Farbwert", (filament, _) => filament.ColorValue),
        ("Durchmesser in mm", (filament, _) => filament.DiameterMillimeters?.ToString("0.00", German)),
        ("Nenngewicht in g", (filament, _) => filament.NominalWeightGrams.ToString(German)),
        ("Restmenge in g", (filament, _) => filament.RemainingGrams.ToString(German)),
        ("Restmenge in %", (filament, _) => filament.RemainingPercent.ToString(German)),
        ("Ungeöffnet", (filament, _) => filament.IsUnopened ? "ja" : "nein"),
        ("Verborgen", (filament, _) => filament.IsHidden ? "ja" : "nein"),
        ("Verliehen an", (_, lentTo) => lentTo),
        ("Notiz", (filament, _) => filament.Note),
    ];

    public static void MapInventoryExport(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet(Path, async (HttpContext context, InventoryService inventory, RequestService requests, InstanceClock clock) =>
        {
            var owner = context.User.AccountId();
            var view = await inventory.GetInventoryAsync(owner);
            var lentTo = await requests.LentToAsync(owner, [.. view.Filaments.Select(filament => filament.Id)]);
            return Results.File(
                [.. Utf8WithByteOrderMark.Preamble, .. Utf8WithByteOrderMark.GetBytes(Csv(view.Filaments, lentTo))],
                "text/csv; charset=utf-8",
                $"bestand-{clock.Today:yyyy-MM-dd}.csv");
        });

    private static string Csv(IEnumerable<Filament> filaments, IReadOnlyDictionary<Guid, string> lentTo)
    {
        var csv = new StringBuilder();
        Append(csv, Columns.Select(column => column.Heading));
        foreach (var filament in filaments)
        {
            Append(csv, Columns.Select(column => column.Value(filament, lentTo.GetValueOrDefault(filament.Id))));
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
    /// so that free text never splits a row or a column. A text a spreadsheet program would take for a formula
    /// gets a leading apostrophe, so that it stays text when the file is opened.
    /// </summary>
    private static string Field(string? text)
    {
        if (text is null)
        {
            return string.Empty;
        }

        if (text is [ '=' or '+' or '-' or '@' or '\t' or '\r', ..])
        {
            text = "'" + text;
        }

        return text.IndexOfAny([Separator, '"', '\r', '\n']) >= 0 ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }
}
