using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Circle;
using FilamentWorkshop.Core.Inventory;

namespace FilamentWorkshop.Core.Requests;

public sealed class RequestService(
    IRequestRepository requests,
    IFilamentRepository filaments,
    ISharingRepository sharings,
    IAccounts accounts,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    /// <summary>
    /// Asks the owner for one of their filaments. Only a filament visible to the requester can be asked for,
    /// and only once at a time; other friends may ask for the same one all the same.
    /// </summary>
    /// <param name="grams">The amount asked for; null for none.</param>
    /// <param name="message">Null or blank for none.</param>
    public async Task<MakeRequestResult> MakeAsync(Guid requesterId, Guid ownerId, Guid filamentId, int? grams, string? message)
    {
        if (grams < 1)
        {
            return new(MakeRequestOutcome.InvalidAmount);
        }

        return await unitOfWork.InTransactionAsync(async () =>
        {
            if (await filaments.FindAsync(ownerId, filamentId) is not { } filament
                || !filament.IsVisibleTo(requesterId, await sharings.GetAsync(ownerId)))
            {
                return new MakeRequestResult(MakeRequestOutcome.NotFound);
            }

            if (await requests.FindRunningAsync(requesterId, filamentId) is { } running)
            {
                return new MakeRequestResult(MakeRequestOutcome.AlreadyRunning, running.Id);
            }

            var request = new Request
            {
                FilamentId = filament.Id,
                OwnerId = ownerId,
                RequesterId = requesterId,
                Manufacturer = filament.Manufacturer,
                Material = filament.Material,
                ColorName = filament.ColorName,
                ColorValue = filament.ColorValue,
                Grams = grams,
                Message = TrimmedOrNull(message),
                CreatedAt = clock.GetUtcNow(),
            };
            Enter(request, RequestState.Open);
            await requests.AddAsync(request);
            return new MakeRequestResult(MakeRequestOutcome.Made, request.Id);
        });
    }

    /// <summary>The requester's running request for the filament, if they have one.</summary>
    public async Task<Guid?> FindRunningAsync(Guid requesterId, Guid filamentId) =>
        (await requests.FindRunningAsync(requesterId, filamentId))?.Id;

    /// <summary>The user's requests, on either side.</summary>
    public async Task<RequestLists> ListAsync(Guid userId)
    {
        var names = await UserNamesAsync(userId);
        var all = (await requests.ListInvolvingAsync(userId))
            .Select(request => request.SideOf(userId) is { } side ? View(request, side, names) : null)
            .OfType<RequestView>()
            .ToList();
        return new RequestLists(
            [.. all.Where(view => view.Side == Party.Owner)],
            [.. all.Where(view => view.Side == Party.Requester)]);
    }

    /// <summary>The request as the user sees it; null if they take no part in it.</summary>
    public async Task<RequestView?> GetAsync(Guid userId, Guid requestId)
    {
        if (await requests.FindAsync(requestId) is not { } request || request.SideOf(userId) is not { } side)
        {
            return null;
        }

        var view = View(request, side, await UserNamesAsync(userId));
        if (side == Party.Owner && request.FilamentId is { } filamentId && await filaments.FindAsync(request.OwnerId, filamentId) is { } filament)
        {
            view = view with { OwnRemainingGrams = filament.RemainingGrams };
        }

        return view;
    }

    public Task<TransitionOutcome> AcceptAsync(Guid ownerId, Guid requestId, string? reply) =>
        TransitionAsync(ownerId, requestId, RequestTransition.Accept, request => SetReply(request, reply));

    /// <summary>
    /// Declines an open or accepted request. The reply, or its absence, replaces one given on accepting,
    /// so that a declined request never shows the words of an acceptance.
    /// </summary>
    public Task<TransitionOutcome> DeclineAsync(Guid ownerId, Guid requestId, string? reply) =>
        TransitionAsync(ownerId, requestId, RequestTransition.Decline, request => SetReply(request, reply));

    public Task<TransitionOutcome> WithdrawAsync(Guid requesterId, Guid requestId) =>
        TransitionAsync(requesterId, requestId, RequestTransition.Withdraw, _ => { });

    /// <summary>
    /// The one way a request moves on: by a row of the table of transitions, taken by the side that row
    /// names, with the effect that row has. Refused if the table does not allow it.
    /// </summary>
    private async Task<TransitionOutcome> TransitionAsync(Guid userId, Guid requestId, RequestTransition transition, Action<Request> effect) =>
        await unitOfWork.InTransactionAsync(async () =>
        {
            if (await requests.FindAsync(requestId) is not { } request || request.SideOf(userId) is not { } side)
            {
                return TransitionOutcome.NotFound;
            }

            if (!transition.IsAllowed(request.State, side))
            {
                return TransitionOutcome.NotAllowed;
            }

            effect(request);
            Enter(request, transition.To);
            await requests.SaveChangesAsync();
            return TransitionOutcome.Done;
        });

    /// <summary>
    /// What every new state of a request comes with, the first one included. Whatever else every change
    /// brings about (marking it unread for the other side, reporting it) belongs here, so that none goes without it.
    /// </summary>
    private void Enter(Request request, RequestState state)
    {
        request.State = state;
        request.ChangedAt = clock.GetUtcNow();
    }

    private static void SetReply(Request request, string? reply) => request.Reply = TrimmedOrNull(reply);

    private async Task<Dictionary<Guid, string>> UserNamesAsync(Guid userId) =>
        (await accounts.ListFriendsAsync(userId)).ToDictionary(friend => friend.Id, friend => friend.UserName);

    private static RequestView View(Request request, Party side, Dictionary<Guid, string> names)
    {
        return new RequestView(request, side, names.GetValueOrDefault(request.OtherThan(side), string.Empty));
    }

    private static string? TrimmedOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
