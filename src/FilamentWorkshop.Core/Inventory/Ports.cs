namespace FilamentWorkshop.Core.Inventory;

public interface IFilamentRepository
{
    Task AddAsync(IReadOnlyCollection<Filament> filaments);

    /// <summary>The inventory of one user, in the order it is shown in.</summary>
    Task<IReadOnlyList<Filament>> ListByOwnerAsync(Guid ownerId);
}
