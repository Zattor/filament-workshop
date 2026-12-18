namespace FilamentWorkshop.Core.Circle;

public interface ISharingRepository
{
    Task<Sharing> GetAsync(Guid ownerId);

    /// <summary>Takes the friend out; nothing happens if they are out already.</summary>
    Task ExcludeAsync(Guid ownerId, Guid friendId);

    /// <summary>Takes the friend back in; nothing happens if they are in already.</summary>
    Task IncludeAsync(Guid ownerId, Guid friendId);
}
