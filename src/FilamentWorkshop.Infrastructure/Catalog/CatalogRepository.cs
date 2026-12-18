using FilamentWorkshop.Core.Catalog;
using FilamentWorkshop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FilamentWorkshop.Infrastructure.Catalog;

internal sealed class CatalogRepository(AppDbContext database) : ICatalogRepository
{
    private const string CaseInsensitive = "NOCASE";

    public async Task<string?> GetVersionAsync() =>
        await database.CatalogVersions.AsNoTracking().Select(version => version.Version).SingleOrDefaultAsync();

    public async Task ReplaceAsync(CatalogSnapshot snapshot)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        await database.Database.ExecuteSqlRawAsync("DELETE FROM CatalogSizes; DELETE FROM CatalogVariants; DELETE FROM CatalogVersions;");

        database.CatalogVariants.AddRange(snapshot.Variants);
        database.CatalogVersions.Add(new CatalogVersion { Version = snapshot.Version });
        await database.SaveChangesAsync();
        database.ChangeTracker.Clear();

        await transaction.CommitAsync();
    }

    public async Task<IReadOnlyList<CatalogVariant>> SearchAsync(IReadOnlyList<string> words, int limit)
    {
        var variants = database.CatalogVariants.AsNoTracking();
        foreach (var word in words)
        {
            // SQLite's LIKE ignores the case of ASCII letters; the word is taken literally.
            var pattern = "%" + word.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
            variants = variants.Where(variant =>
                EF.Functions.Like(variant.Manufacturer, pattern, @"\")
                || EF.Functions.Like(variant.Material, pattern, @"\")
                || EF.Functions.Like(variant.ProductName!, pattern, @"\")
                || EF.Functions.Like(variant.ColorName, pattern, @"\"));
        }

        return await variants
            .OrderBy(variant => variant.IsDiscontinued)
            .ThenBy(variant => EF.Functions.Collate(variant.Manufacturer, CaseInsensitive))
            .ThenBy(variant => EF.Functions.Collate(variant.ProductName, CaseInsensitive))
            .ThenBy(variant => EF.Functions.Collate(variant.ColorName, CaseInsensitive))
            .ThenBy(variant => variant.Id)
            .Take(limit)
            .ToListAsync();
    }

    public async Task<CatalogVariant?> FindAsync(string id) =>
        await database.CatalogVariants.AsNoTracking().SingleOrDefaultAsync(variant => variant.Id == id);

    public async Task<IReadOnlyList<string>> ListManufacturersAsync() =>
        await database.CatalogVariants.Select(variant => variant.Manufacturer).Distinct().ToListAsync();

    public async Task<IReadOnlyList<string>> ListMaterialsAsync() =>
        await database.CatalogVariants.Select(variant => variant.Material).Distinct().ToListAsync();
}

/// <summary>The version of the snapshot the catalogue tables hold: one row, or none before the first import.</summary>
internal sealed class CatalogVersion
{
    public int Id { get; set; }

    public required string Version { get; set; }
}
