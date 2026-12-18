using FilamentWorkshop.Core.Inventory;

namespace FilamentWorkshop.Core.Catalog;

/// <summary>Suggestions for adding a filament: from the own inventory and from the catalogue.</summary>
public sealed class CatalogService(ICatalogSource source, ICatalogRepository catalog, IFilamentRepository filaments)
{
    public const int MaximumOwnHits = 5;
    public const int MaximumCatalogHits = 20;

    /// <summary>
    /// Brings the catalogue tables to the snapshot that ships with the application, if it is
    /// a different one than they hold. Nothing changes when no snapshot ships.
    /// </summary>
    /// <returns>Whether the tables were replaced.</returns>
    public async Task<bool> ImportAsync()
    {
        if (await source.ReadAsync() is not { } snapshot || snapshot.Version == await catalog.GetVersionAsync())
        {
            return false;
        }

        // The catalogue comes from third parties: a variant without a proper colour value is left out.
        await catalog.ReplaceAsync(snapshot with
        {
            Variants = [.. snapshot.Variants.Select(Normalized).Where(variant => FilamentRules.IsColorValue(variant.ColorValue))],
        });
        return true;
    }

    /// <summary>
    /// The colour value as filaments keep it, no product name that merely repeats the material, and only the sizes a filament can take, each once:
    /// a refill and a spool of the same weight are one size here.
    /// </summary>
    private static CatalogVariant Normalized(CatalogVariant variant) => new()
    {
        Id = variant.Id,
        Manufacturer = variant.Manufacturer.Trim(),
        Material = variant.Material.Trim(),
        // Many products are named after their material alone; such a name says nothing more.
        ProductName = string.IsNullOrWhiteSpace(variant.ProductName)
            || string.Equals(variant.ProductName.Trim(), variant.Material.Trim(), StringComparison.OrdinalIgnoreCase)
                ? null
                : variant.ProductName.Trim(),
        ColorName = variant.ColorName.Trim(),
        ColorValue = variant.ColorValue.Trim().ToLowerInvariant(),
        IsDiscontinued = variant.IsDiscontinued,
        Sizes =
        [
            .. variant.Sizes
                .Where(size => FilamentRules.DiametersMillimeters.Contains(size.DiameterMillimeters)
                    && size.NominalWeightGrams is >= 1 and <= FilamentRules.MaximumNominalWeightGrams)
                .Distinct()
                .Order(Comparer<CatalogSize>.Create(BySize)),
        ],
    };

    /// <summary>The version of the catalogue in use; null if there is none.</summary>
    public Task<string?> GetVersionAsync() => catalog.GetVersionAsync();

    /// <summary>
    /// What matches the search text: filaments from the owner's inventory, alike ones once, and
    /// variants from the catalogue, those no longer available included. An empty text matches nothing.
    /// </summary>
    public async Task<Suggestions> SuggestAsync(Guid ownerId, string? text)
    {
        var words = Words(text);
        if (words.Count == 0)
        {
            return new([], []);
        }

        var own = (await filaments.ListByOwnerAsync(ownerId))
            .Where(filament => words.All(word => Matches(word,
                filament.Manufacturer, filament.Material, filament.ProductName, filament.ColorName)))
            .DistinctBy(filament => (
                filament.Manufacturer, filament.Material, filament.ProductName, filament.ColorName,
                filament.ColorValue, filament.DiameterMillimeters, filament.NominalWeightGrams))
            .Take(MaximumOwnHits)
            .ToList();

        return new(own, await catalog.SearchAsync(words, MaximumCatalogHits));
    }

    /// <summary>One variant of the catalogue, its sizes smallest diameter and weight first; null if there is none such.</summary>
    public async Task<CatalogVariant?> GetVariantAsync(string id)
    {
        var variant = await catalog.FindAsync(id);
        variant?.Sizes.Sort(BySize);
        return variant;
    }

    private static int BySize(CatalogSize one, CatalogSize other) =>
        one.DiameterMillimeters != other.DiameterMillimeters
            ? one.DiameterMillimeters.CompareTo(other.DiameterMillimeters)
            : one.NominalWeightGrams.CompareTo(other.NominalWeightGrams);

    /// <summary>
    /// Spellings of manufacturers and materials to offer while typing, from the catalogue and the
    /// owner's inventory; spellings that differ only in case appear once. They are no fixed list.
    /// </summary>
    public async Task<InputHelp> GetInputHelpAsync(Guid ownerId)
    {
        var own = await filaments.ListByOwnerAsync(ownerId);
        return new(
            Merge(own.Select(filament => filament.Manufacturer), await catalog.ListManufacturersAsync()),
            Merge(own.Select(filament => filament.Material), await catalog.ListMaterialsAsync()));
    }

    private static string[] Merge(IEnumerable<string> own, IEnumerable<string> fromCatalog) =>
        [.. own.Concat(fromCatalog).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];

    private static List<string> Words(string? text) =>
        [.. (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct()];

    private static bool Matches(string word, params string?[] texts) =>
        texts.Any(text => text?.Contains(word, StringComparison.CurrentCultureIgnoreCase) == true);
}

/// <param name="Own">Filaments of the own inventory to duplicate; shown above the catalogue.</param>
/// <param name="Catalog">Variants of the catalogue.</param>
public sealed record Suggestions(IReadOnlyList<Filament> Own, IReadOnlyList<CatalogVariant> Catalog);

/// <summary>Spellings to offer while typing manufacturer and material.</summary>
public sealed record InputHelp(IReadOnlyList<string> Manufacturers, IReadOnlyList<string> Materials);
