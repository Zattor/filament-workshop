using System.Globalization;

namespace FilamentWorkshop.Core.Inventory;

/// <summary>
/// The palette (Palette): the fixed choice of basic colours, the same for every user,
/// from which the colour value of a filament is picked. A tone of one's own does not change it.
/// </summary>
public static class Palette
{
    public static readonly IReadOnlyList<PaletteColor> Colors =
    [
        new("#1a1a1a", "Schwarz"),
        new("#ffffff", "Weiß"),
        new("#8c8c8c", "Grau"),
        new("#c0c0c0", "Silber"),
        new("#d62828", "Rot"),
        new("#f77f00", "Orange"),
        new("#ffd60a", "Gelb"),
        new("#2a9d3f", "Grün"),
        new("#1aa6a6", "Türkis"),
        new("#1d5fd1", "Blau"),
        new("#7b2cbf", "Violett"),
        new("#ff6fae", "Rosa"),
        new("#7a4a21", "Braun"),
        new("#e6d3b0", "Beige"),
        new("#c9a227", "Gold"),
    ];

    /// <summary>The colour of the palette that lies nearest to a colour value, by distance in RGB.</summary>
    /// <param name="colorValue">A colour value as <c>#rrggbb</c>.</param>
    /// <returns>Null if the colour value is none.</returns>
    public static PaletteColor? NearestTo(string colorValue) =>
        Rgb(colorValue) is { } rgb
            ? Colors.MinBy(color => Distance(Rgb(color.Value)!.Value, rgb))
            : null;

    private static int Distance((int R, int G, int B) one, (int R, int G, int B) other) =>
        (one.R - other.R) * (one.R - other.R) + (one.G - other.G) * (one.G - other.G) + (one.B - other.B) * (one.B - other.B);

    private static (int R, int G, int B)? Rgb(string colorValue) =>
        colorValue.Length == 7 && colorValue[0] == '#'
        && int.TryParse(colorValue.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value)
            ? ((value >> 16) & 0xff, (value >> 8) & 0xff, value & 0xff)
            : null;
}

/// <param name="Value">The colour value as <c>#rrggbb</c>.</param>
/// <param name="Name">The colour name the form suggests when this colour is picked.</param>
public sealed record PaletteColor(string Value, string Name);
