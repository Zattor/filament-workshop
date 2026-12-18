using System.Globalization;
using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Inventory;

namespace FilamentWorkshop.Core.Circle;

/// <summary>The circle (Kreis) from the point of view of one user: their friends and what each of them lets them see.</summary>
public sealed class CircleService(IAccounts accounts, IFilamentRepository filaments, ISharingRepository sharings)
{
    private static readonly StringComparer ByUserName = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), ignoreCase: true);

    /// <summary>Every other user of the instance, in the order of their user names.</summary>
    public async Task<IReadOnlyList<Friend>> ListFriendsAsync(Guid viewerId) =>
        [.. (await accounts.ListFriendsAsync(viewerId)).OrderBy(friend => friend.UserName, ByUserName)];

    /// <summary>
    /// The filaments of a friend that are visible to the viewer, in the order the owner sees them in.
    /// The operator is a viewer like any other.
    /// </summary>
    /// <returns>Null if the friend is none: the viewer themself, or no user of the instance.</returns>
    public async Task<FriendInventory?> GetFriendInventoryAsync(Guid viewerId, Guid friendId)
    {
        if ((await accounts.ListFriendsAsync(viewerId)).FirstOrDefault(friend => friend.Id == friendId) is not { } owner)
        {
            return null;
        }

        var sharing = await sharings.GetAsync(friendId);
        var all = await filaments.ListByOwnerAsync(friendId);
        return new FriendInventory(owner, [.. all.Where(filament => filament.IsVisibleTo(viewerId, sharing)).Select(FriendFilament.Of)]);
    }

    /// <summary>Every friend of the owner, in the order of their user names, each with whether the owner's sharing includes them.</summary>
    public async Task<IReadOnlyList<SharedFriend>> GetSharingAsync(Guid ownerId)
    {
        var sharing = await sharings.GetAsync(ownerId);
        return [.. (await ListFriendsAsync(ownerId)).Select(friend => new SharedFriend(friend, sharing.Includes(friend.Id)))];
    }

    /// <summary>
    /// Takes a friend out of the owner's sharing. They get no notice of it.
    /// Nothing happens if the given one is no friend of the owner.
    /// </summary>
    public async Task ExcludeAsync(Guid ownerId, Guid friendId)
    {
        if (await IsFriendAsync(ownerId, friendId))
        {
            await sharings.ExcludeAsync(ownerId, friendId);
        }
    }

    /// <summary>
    /// Takes a friend back into the owner's sharing.
    /// Nothing happens if the given one is no friend of the owner.
    /// </summary>
    public async Task IncludeAsync(Guid ownerId, Guid friendId)
    {
        if (await IsFriendAsync(ownerId, friendId))
        {
            await sharings.IncludeAsync(ownerId, friendId);
        }
    }

    private async Task<bool> IsFriendAsync(Guid userId, Guid friendId) =>
        (await accounts.ListFriendsAsync(userId)).Any(friend => friend.Id == friendId);
}
