using System.Globalization;
using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Inventory;
using FilamentWorkshop.Core.Requests;

namespace FilamentWorkshop.Core.Circle;

/// <summary>The circle (Kreis) from the point of view of one user: their friends and what each of them lets them see.</summary>
public sealed class CircleService(
    IAccounts accounts,
    IFilamentRepository filaments,
    ISharingRepository sharings,
    IRequestRepository requests,
    IUnitOfWork unitOfWork,
    RequestService requestService)
{
    private static readonly StringComparer ByUserName = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), ignoreCase: true);

    /// <summary>Orders the details of filaments as German readers expect, ignoring case.</summary>
    private static readonly StringComparer ByDetail = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), ignoreCase: true);

    private static readonly CompareInfo German = CultureInfo.GetCultureInfo("de-DE").CompareInfo;

    /// <summary>The endings a German colour adjective takes, so that "schwarzes PETG" names the colour too.</summary>
    private static readonly string[] AdjectiveEndings = ["", "e", "en", "er", "es", "em"];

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
        return new FriendInventory(owner, await AsSeenByFriendAsync([.. all.Where(filament => filament.IsVisibleTo(viewerId, sharing))]));
    }

    /// <summary>Every friend of the owner, in the order of their user names, each with whether the owner's sharing includes them.</summary>
    public async Task<IReadOnlyList<SharedFriend>> GetSharingAsync(Guid ownerId)
    {
        var sharing = await sharings.GetAsync(ownerId);
        return [.. (await ListFriendsAsync(ownerId)).Select(friend => new SharedFriend(friend, sharing.Includes(friend.Id)))];
    }

    /// <summary>
    /// Takes a friend out of the owner's sharing. They get no notice of it, other than that their running
    /// requests to the owner lapse, which names no reason.
    /// Nothing happens if the given one is no friend of the owner.
    /// </summary>
    public async Task ExcludeAsync(Guid ownerId, Guid friendId)
    {
        if (!await IsFriendAsync(ownerId, friendId))
        {
            return;
        }

        var lapsed = await unitOfWork.InTransactionAsync(async () =>
        {
            await sharings.ExcludeAsync(ownerId, friendId);
            return await requestService.LapseBetweenAsync(ownerId, friendId);
        });
        await requestService.DeliverAsync(lapsed);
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

    /// <summary>
    /// Every filament of the friends that is visible to the viewer and matches each word of the text:
    /// a word matches if manufacturer, material, product name or colour name contain it, or if it names
    /// a colour of the palette and the colour value of the filament lies nearest to that colour.
    /// </summary>
    /// <returns>The hits in the order of their details, then of their owners; none for a text without words.</returns>
    public async Task<IReadOnlyList<CircleHit>> SearchAsync(Guid viewerId, string? text)
    {
        var words = (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return [];
        }

        var hits = new List<CircleHit>();
        foreach (var friend in await accounts.ListFriendsAsync(viewerId))
        {
            var sharing = await sharings.GetAsync(friend.Id);
            Filament[] found =
            [
                .. (await filaments.ListByOwnerAsync(friend.Id))
                    .Where(filament => filament.IsVisibleTo(viewerId, sharing) && words.All(word => Matches(filament, word))),
            ];
            hits.AddRange((await AsSeenByFriendAsync(found)).Select(filament => new CircleHit(friend, filament)));
        }

        return [.. hits
            .OrderBy(hit => hit.Filament.Manufacturer, ByDetail)
            .ThenBy(hit => hit.Filament.Material, ByDetail)
            .ThenBy(hit => hit.Filament.ProductName ?? string.Empty, ByDetail)
            .ThenBy(hit => hit.Filament.ColorName, ByDetail)
            .ThenBy(hit => hit.Owner.UserName, ByUserName)
            .ThenByDescending(hit => hit.Filament.RemainingGrams)];
    }

    /// <summary>The filaments as a friend sees them, each with whether it is lent.</summary>
    private async Task<IReadOnlyList<FriendFilament>> AsSeenByFriendAsync(IReadOnlyList<Filament> visible)
    {
        var lent = (await requests.ListHandedOverAsync([.. visible.Select(filament => filament.Id)]))
            .Select(request => request.FilamentId)
            .ToHashSet();
        return [.. visible.Select(filament => FriendFilament.Of(filament, lent.Contains(filament.Id)))];
    }

    private static bool Matches(Filament filament, string word) =>
        new[] { filament.Manufacturer, filament.Material, filament.ProductName, filament.ColorName }
            .Any(detail => detail is not null && German.IndexOf(detail, word, CompareOptions.IgnoreCase) >= 0)
        || (Palette.NearestTo(filament.ColorValue) is { } nearest
            && AdjectiveEndings.Any(ending => German.Compare(nearest.Name + ending, word, CompareOptions.IgnoreCase) == 0));
}
