using System.Text.RegularExpressions;

namespace FilamentWorkshop.Web.Components;

/// <summary>
/// Numbers as forms receive them. They arrive as text and are read here, because the form binding
/// would report "1.000" or "viele" in English.
/// </summary>
public static partial class GermanNumber
{
    /// <summary>Reads a whole number as it is written in German, "1.000" included; null if it is none.</summary>
    public static int? WholeNumber(string? text) =>
        text is not null && WholeNumberPattern().IsMatch(text.Trim()) && int.TryParse(text.Trim().Replace(".", string.Empty), out var number)
            ? number
            : null;

    [GeneratedRegex(@"^(\d+|\d{1,3}(\.\d{3})+)$")]
    private static partial Regex WholeNumberPattern();
}
