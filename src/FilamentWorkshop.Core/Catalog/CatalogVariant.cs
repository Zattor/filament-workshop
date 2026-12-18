namespace FilamentWorkshop.Core.Catalog;

/// <summary>
/// A colour variant of the catalogue (Katalog): what one suggestion copies into a new filament.
/// The filament stays independent of it afterwards; only the catalogue id is kept as a reference.
/// </summary>
public sealed class CatalogVariant
{
    /// <summary>The id the Open Filament Database gives the variant (Katalogkennung).</summary>
    public required string Id { get; init; }

    public required string Manufacturer { get; init; }

    public required string Material { get; init; }

    public string? ProductName { get; init; }

    public required string ColorName { get; init; }

    /// <summary>The colour value (Farbwert) as <c>#rrggbb</c> in lower case, as the catalogue gives it.</summary>
    public required string ColorValue { get; init; }

    /// <summary>The catalogue lists the variant as no longer available; it is suggested all the same.</summary>
    public bool IsDiscontinued { get; init; }

    /// <summary>The sizes the variant is sold in, smallest diameter and weight first.</summary>
    public List<CatalogSize> Sizes { get; init; } = [];
}

/// <summary>One size of a catalogue variant: it supplies nominal weight (Nenngewicht) and diameter.</summary>
public sealed record CatalogSize(int NominalWeightGrams, decimal DiameterMillimeters);

/// <summary>A whole catalogue as it ships with one version of the application.</summary>
/// <param name="Version">The snapshot's own version; a different one replaces the catalogue.</param>
public sealed record CatalogSnapshot(string Version, IReadOnlyList<CatalogVariant> Variants);
