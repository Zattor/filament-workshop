using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FilamentWorkshop.Infrastructure.Inventory;

internal sealed class FilamentRepository(AppDbContext database) : IFilamentRepository
{
    /// <summary>SQLite's collation that ignores the case of ASCII letters, so "eSun" stands before "Prusament".</summary>
    private const string CaseInsensitive = "NOCASE";

    public async Task AddAsync(IReadOnlyCollection<Filament> filaments)
    {
        database.Filaments.AddRange(filaments);
        await database.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<Filament>> ListByOwnerAsync(Guid ownerId) =>
        await database.Filaments
            .AsNoTracking()
            .Where(filament => filament.OwnerId == ownerId)
            .OrderBy(filament => EF.Functions.Collate(filament.Manufacturer, CaseInsensitive))
            .ThenBy(filament => EF.Functions.Collate(filament.Material, CaseInsensitive))
            .ThenBy(filament => EF.Functions.Collate(filament.ProductName, CaseInsensitive))
            .ThenBy(filament => EF.Functions.Collate(filament.ColorName, CaseInsensitive))
            .ThenByDescending(filament => filament.RemainingGrams)
            .ThenBy(filament => filament.Id)
            .ToListAsync();

    public async Task<Filament?> FindAsync(Guid ownerId, Guid filamentId) =>
        await database.Filaments.SingleOrDefaultAsync(filament => filament.Id == filamentId && filament.OwnerId == ownerId);

    public async Task SaveChangesAsync() => await database.SaveChangesAsync();

    public async Task RemoveAsync(Filament filament)
    {
        database.Filaments.Remove(filament);
        await database.SaveChangesAsync();
    }
}
