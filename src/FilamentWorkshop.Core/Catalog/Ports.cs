namespace FilamentWorkshop.Core.Catalog;

/// <summary>The catalogue snapshot that ships with the application; read locally, never fetched from third parties.</summary>
public interface ICatalogSource
{
    /// <returns>The snapshot; null if none ships with this installation.</returns>
    Task<CatalogSnapshot?> ReadAsync();
}

/// <summary>The catalogue tables of the instance.</summary>
public interface ICatalogRepository
{
    /// <summary>The version of the snapshot the tables hold; null before the first import.</summary>
    Task<string?> GetVersionAsync();

    /// <summary>Replaces everything in the tables with the snapshot, as a whole or not at all.</summary>
    Task ReplaceAsync(CatalogSnapshot snapshot);

    /// <summary>
    /// Variants in which every word occurs in manufacturer, material, product name or colour name,
    /// whatever the case; available ones first.
    /// </summary>
    Task<IReadOnlyList<CatalogVariant>> SearchAsync(IReadOnlyList<string> words, int limit);

    Task<CatalogVariant?> FindAsync(string id);

    Task<IReadOnlyList<string>> ListManufacturersAsync();

    Task<IReadOnlyList<string>> ListMaterialsAsync();
}
