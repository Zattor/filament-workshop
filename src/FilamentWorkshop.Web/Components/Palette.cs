namespace FilamentWorkshop.Web.Components;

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
}

/// <param name="Value">The colour value as <c>#rrggbb</c>.</param>
/// <param name="Name">The colour name the form suggests when this colour is picked.</param>
public sealed record PaletteColor(string Value, string Name);
