namespace FilamentWorkshop.Core.Inventory;

public interface IFilamentRepository
{
    Task AddAsync(IReadOnlyCollection<Filament> filaments);

    /// <summary>The inventory of one user, in the order it is shown in.</summary>
    Task<IReadOnlyList<Filament>> ListByOwnerAsync(Guid ownerId);

    /// <summary>The filament if it lies in the owner's inventory; changes to it are kept by <see cref="SaveChangesAsync"/>.</summary>
    Task<Filament?> FindAsync(Guid ownerId, Guid filamentId);

    /// <summary>Keeps the changes made to filaments found with <see cref="FindAsync"/>.</summary>
    Task SaveChangesAsync();

    /// <summary>Takes the filament out of its inventory at once, like <see cref="AddAsync"/> puts filaments in.</summary>
    Task RemoveAsync(Filament filament);
}
