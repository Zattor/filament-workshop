using System.Globalization;
using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Inventory;

namespace FilamentWorkshop.Core.Circle;

/// <summary>The circle (Kreis) from the point of view of one user: their friends and what each of them lets them see.</summary>
public sealed class CircleService(IAccounts accounts, IFilamentRepository filaments)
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

        var all = await filaments.ListByOwnerAsync(friendId);
        return new FriendInventory(owner, [.. all.Where(filament => filament.IsVisibleTo(viewerId)).Select(FriendFilament.Of)]);
    }
}
