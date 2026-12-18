using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using FilamentWorkshop.Core.Catalog;

namespace FilamentWorkshop.Infrastructure.Catalog;

/// <summary>
/// Reads the export <c>all.json</c> of the Open Filament Database from a local file, gzipped
/// (<c>.gz</c>) or not. A brand, its materials and filaments, their colour variants and the
/// sizes of each variant come as flat lists joined by ids; one catalogue variant is put together
/// from all of them.
/// </summary>
/// <param name="path">The file; none there means no catalogue ships with this installation.</param>
internal sealed class OpenFilamentDatabaseSnapshot(string path) : ICatalogSource
{
    public async Task<CatalogSnapshot?> ReadAsync()
    {
        if (!File.Exists(path))
        {
            return null;
        }

        await using var file = File.OpenRead(path);
        await using Stream json = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)
            ? new GZipStream(file, CompressionMode.Decompress)
            : file;
        var export = await JsonSerializer.DeserializeAsync<Export>(json)
            ?? throw new InvalidDataException($"The catalogue snapshot {path} is empty.");

        var brands = export.Brands.ToDictionary(brand => brand.Id);
        var materials = export.Materials.ToDictionary(material => material.Id);
        var filaments = export.Filaments.ToDictionary(filament => filament.Id);
        var sizes = export.Sizes.ToLookup(size => size.VariantId);

        var variants = new List<CatalogVariant>();
        foreach (var variant in export.Variants)
        {
            if (!filaments.TryGetValue(variant.FilamentId, out var filament)
                || !brands.TryGetValue(filament.BrandId, out var brand))
            {
                continue;
            }

            variants.Add(new CatalogVariant
            {
                Id = variant.Id,
                Manufacturer = brand.Name,
                Material = materials.TryGetValue(filament.MaterialId, out var material) ? material.Material : filament.Material ?? string.Empty,
                ProductName = filament.Name,
                ColorName = variant.Name,
                ColorValue = variant.ColorHex,
                IsDiscontinued = variant.Discontinued || filament.Discontinued,
                Sizes = [.. sizes[variant.Id].Select(size => new CatalogSize((int)size.FilamentWeight, size.Diameter))],
            });
        }

        return new CatalogSnapshot(export.Version, variants);
    }

    private sealed record Export(
        [property: JsonPropertyName("version")] string Version,
        [property: JsonPropertyName("brands")] List<Brand> Brands,
        [property: JsonPropertyName("materials")] List<MaterialEntry> Materials,
        [property: JsonPropertyName("filaments")] List<FilamentEntry> Filaments,
        [property: JsonPropertyName("variants")] List<Variant> Variants,
        [property: JsonPropertyName("sizes")] List<Size> Sizes);

    private sealed record Brand(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("name")] string Name);

    private sealed record MaterialEntry(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("material")] string Material);

    private sealed record FilamentEntry(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("brand_id")] string BrandId,
        [property: JsonPropertyName("material_id")] string MaterialId,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("material")] string? Material,
        [property: JsonPropertyName("discontinued")] bool Discontinued);

    private sealed record Variant(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("filament_id")] string FilamentId,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("color_hex")] string ColorHex,
        [property: JsonPropertyName("discontinued")] bool Discontinued);

    private sealed record Size(
        [property: JsonPropertyName("variant_id")] string VariantId,
        [property: JsonPropertyName("filament_weight")] decimal FilamentWeight,
        [property: JsonPropertyName("diameter")] decimal Diameter);
}
