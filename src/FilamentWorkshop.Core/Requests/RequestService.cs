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
    IPushDelivery push,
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

        var (result, events) = await unitOfWork.InTransactionAsync(async () =>
        {
            if (await filaments.FindAsync(ownerId, filamentId) is not { } filament
                || !filament.IsVisibleTo(requesterId, await sharings.GetAsync(ownerId)))
            {
                return (new MakeRequestResult(MakeRequestOutcome.NotFound), NoEvents);
            }

            if (await requests.FindRunningAsync(requesterId, filamentId) is { } running)
            {
                return (new MakeRequestResult(MakeRequestOutcome.AlreadyRunning, running.Id), NoEvents);
            }

            var request = new Request
            {
                Id = Guid.NewGuid(), // known before it is kept, for the event that reports it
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
            var entered = await EnterAsync(request, RequestState.Open, Party.Requester);
            await requests.AddAsync(request);
            return (new MakeRequestResult(MakeRequestOutcome.Made, request.Id), entered);
        });
        await DeliverAsync(events);
        return result;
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

    /// <summary>How many of the user's requests, on either side, are unread for them.</summary>
    /// <param name="opened">A request the user is opening right now, which counts as read whatever it says yet.</param>
    public Task<int> CountUnreadAsync(Guid userId, Guid? opened = null) => requests.CountUnreadAsync(userId, opened);

    /// <summary>
    /// Opens the request as the user: it shows as they see it and is no longer unread for them.
    /// Null if they take no part in it.
    /// </summary>
    public async Task<RequestView?> OpenAsync(Guid userId, Guid requestId)
    {
        // Not interleaved with a change by the other side, which would otherwise be marked read unseen.
        var opened = await unitOfWork.InTransactionAsync(async () =>
        {
            if (await requests.FindAsync(requestId) is not { } request || request.SideOf(userId) is not { } side)
            {
                return ((Request Request, Party Side)?)null;
            }

            if (request.IsUnreadBy(side))
            {
                request.MarkUnreadBy(side, false);
                await requests.SaveChangesAsync();
            }

            return ((Request Request, Party Side)?)(request, side);
        });
        if (opened is not { Request: var request, Side: var side })
        {
            return null;
        }

        var view = View(request, side, await UserNamesAsync(userId));
        if (side == Party.Owner && request.FilamentId is { } filamentId && await filaments.FindAsync(request.OwnerId, filamentId) is { } filament)
        {
            view = view with
            {
                OwnRemainingGrams = filament.RemainingGrams,
                IsFilamentLentElsewhere = view.CanHandOver && await HandedOverForAsync(filamentId) is { } lending && lending.Id != request.Id,
            };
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
    /// Deletes a closed request from the user's own list. The other side keeps it and is not told.
    /// Refused while it is running.
    /// </summary>
    public async Task<TransitionOutcome> RemoveFromListAsync(Guid userId, Guid requestId) =>
        await unitOfWork.InTransactionAsync(async () =>
        {
            if (await requests.FindAsync(requestId) is not { } request || request.SideOf(userId) is not { } side)
            {
                return TransitionOutcome.NotFound;
            }

            if (!request.State.IsClosed())
            {
                return TransitionOutcome.NotAllowed;
            }

            // Once the other side's account is deleted, nobody else keeps it.
            if (request.RemoveFor(side))
            {
                requests.Remove(request);
            }

            await requests.SaveChangesAsync();
            return TransitionOutcome.Done;
        });

    /// <summary>
    /// Lets every running request for the filament lapse, as the owner deleting or hiding it brings about.
    /// It runs within the caller's transaction; the events it returns go to <see cref="DeliverAsync"/> once that is kept.
    /// </summary>
    internal async Task<IReadOnlyList<RequestEvent>> LapseForFilamentAsync(Guid filamentId) =>
        await LapseAsync(await requests.ListRunningForFilamentAsync(filamentId), causedBy: Party.Owner);

    /// <summary>
    /// Lets every running request of the requester to the owner lapse, as the owner taking them out of the sharing brings about.
    /// It runs within the caller's transaction; the events it returns go to <see cref="DeliverAsync"/> once that is kept.
    /// </summary>
    internal async Task<IReadOnlyList<RequestEvent>> LapseBetweenAsync(Guid ownerId, Guid requesterId) =>
        await LapseAsync(await requests.ListRunningBetweenAsync(ownerId, requesterId), causedBy: Party.Owner);

    /// <summary>
    /// Leaves the user out of every request they take part in, as deleting their account brings about:
    /// the running ones lapse, unread for the other side alone, and what remains of the closed ones for the other side
    /// keeps no words of theirs. A request neither side keeps any more is deleted.
    /// It runs within the caller's transaction, before the account goes; the events it returns go to
    /// <see cref="DeliverAsync"/> once that is kept.
    /// </summary>
    internal async Task<IReadOnlyList<RequestEvent>> ForgetAccountAsync(Guid userId)
    {
        var involving = await requests.ListEveryInvolvingAsync(userId);
        var events = new List<RequestEvent>();
        foreach (var request in involving)
        {
            // Not SideOf: a request the user already deleted from their own list still holds their words.
            var side = request.OwnerId == userId ? Party.Owner : Party.Requester;
            if (request.State.IsRunning())
            {
                events.AddRange(await LapseAsync([request], causedBy: side));
            }

            if (request.Forget(side))
            {
                requests.Remove(request);
            }
        }

        await requests.SaveChangesAsync();
        return events;
    }

    /// <summary>
    /// The instance ends the requests. They become unread for every side but the one whose doing brought it about.
    /// </summary>
    /// <param name="causedBy">The side whose doing brought it about; null if neither's.</param>
    private async Task<IReadOnlyList<RequestEvent>> LapseAsync(IReadOnlyList<Request> running, Party? causedBy)
    {
        var events = new List<RequestEvent>();
        foreach (var request in running)
        {
            events.AddRange(await EnterAsync(request, RequestState.Lapsed, causedBy));
        }

        await requests.SaveChangesAsync();
        return events;
    }

    /// <summary>
    /// Hands the filament of an accepted request over: it is lent to the requester until it is back and stays
    /// in the owner's inventory. Refused while it is lent for another request.
    /// </summary>
    public Task<TransitionOutcome> HandOverAsync(Guid ownerId, Guid requestId) =>
        TransitionAsync(ownerId, requestId, RequestTransition.HandOver, async request =>
            request.FilamentId is not { } filamentId || await filaments.FindAsync(request.OwnerId, filamentId) is null
                ? TransitionOutcome.NotAllowed
                : await HandedOverForAsync(filamentId) is not null
                    ? TransitionOutcome.FilamentLent
                    : TransitionOutcome.Done);

    /// <summary>
    /// Takes a lent filament back: what was used comes off its remaining amount, which never falls below 0 g,
    /// and it is no longer unopened.
    /// </summary>
    /// <param name="usedGrams">What was used of it; 0 or more.</param>
    public async Task<ReturnResult> ReturnAsync(Guid ownerId, Guid requestId, int usedGrams)
    {
        if (usedGrams < 0)
        {
            return new(TransitionOutcome.InvalidAmount);
        }

        Guid? usedUp = null;
        var outcome = await TransitionAsync(ownerId, requestId, RequestTransition.Return, async request =>
        {
            // A filament deleted meanwhile leaves nothing to take back but the request.
            if (request.FilamentId is { } filamentId && await filaments.FindAsync(request.OwnerId, filamentId) is { } filament)
            {
                usedUp = filament.TakeOff(usedGrams) ? filament.Id : null;
                await filaments.SaveChangesAsync();
            }

            return TransitionOutcome.Done;
        });
        return new(outcome, outcome == TransitionOutcome.Done ? usedUp : null);
    }

    /// <summary>
    /// Gives away part of the filament of an accepted request: the owner's remaining amount falls by it, though
    /// never below 0 g, and it is no longer unopened. Nothing enters the requester's inventory.
    /// Refused while the filament is lent for another request.
    /// </summary>
    /// <param name="grams">At least 1.</param>
    public async Task<GivePartResult> GivePartAsync(Guid ownerId, Guid requestId, int grams)
    {
        if (grams < 1)
        {
            return new(TransitionOutcome.InvalidAmount);
        }

        Guid? usedUp = null;
        var outcome = await TransitionAsync(ownerId, requestId, RequestTransition.GivePart, async request =>
        {
            var (filament, givable) = await GivableFilamentAsync(request);
            if (filament is null || givable != TransitionOutcome.Done)
            {
                return givable;
            }

            usedUp = filament.TakeOff(grams) ? filament.Id : null;
            await filaments.SaveChangesAsync();
            return TransitionOutcome.Done;
        });
        return new(outcome, outcome == TransitionOutcome.Done ? usedUp : null);
    }

    /// <summary>
    /// Gives away the whole filament of an accepted request: it moves into the requester's inventory with every
    /// detail, without their consent, and is not hidden there. Every other running request for it lapses.
    /// Refused while the filament is lent for another request.
    /// </summary>
    public async Task<TransitionOutcome> GiveWholeAsync(Guid ownerId, Guid requestId)
    {
        IReadOnlyList<RequestEvent> lapsed = NoEvents;
        var outcome = await TransitionAsync(ownerId, requestId, RequestTransition.GiveWhole, async request =>
        {
            var (filament, givable) = await GivableFilamentAsync(request);
            if (filament is null || givable != TransitionOutcome.Done)
            {
                return givable;
            }

            filament.ChangeOwner(request.RequesterId);
            lapsed = await LapseAsync(
                [.. (await requests.ListRunningForFilamentAsync(filament.Id)).Where(other => other.Id != request.Id)],
                causedBy: Party.Owner);
            return TransitionOutcome.Done;
        });
        await DeliverAsync(lapsed);
        return outcome;
    }

    /// <summary>
    /// The filament of the request, if it can be given away: it still lies in the owner's inventory and is not lent.
    /// </summary>
    private async Task<(Filament? Filament, TransitionOutcome Outcome)> GivableFilamentAsync(Request request)
    {
        if (request.FilamentId is not { } filamentId || await filaments.FindAsync(request.OwnerId, filamentId) is not { } filament)
        {
            return (null, TransitionOutcome.NotAllowed);
        }

        return await HandedOverForAsync(filamentId) is not null ? (null, TransitionOutcome.FilamentLent) : (filament, TransitionOutcome.Done);
    }

    /// <summary>The owner's filaments that are lent, each with the user name of whom it is lent to.</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> LentToAsync(Guid ownerId, IReadOnlyCollection<Guid> filamentIds)
    {
        var names = await UserNamesAsync(ownerId);
        return (await requests.ListHandedOverAsync(filamentIds))
            .Where(request => request.OwnerId == ownerId && request.FilamentId is not null)
            .ToDictionary(request => request.FilamentId!.Value, request => names.GetValueOrDefault(request.RequesterId, string.Empty));
    }

    /// <summary>The request the filament is lent for, if it is lent.</summary>
    private async Task<Request?> HandedOverForAsync(Guid filamentId) =>
        (await requests.ListHandedOverAsync([filamentId])).FirstOrDefault();

    /// <summary>A transition whose effect never refuses.</summary>
    private Task<TransitionOutcome> TransitionAsync(Guid userId, Guid requestId, RequestTransition transition, Action<Request> effect) =>
        TransitionAsync(userId, requestId, transition, request =>
        {
            effect(request);
            return Task.FromResult(TransitionOutcome.Done);
        });

    /// <summary>
    /// The one way a side moves a request on: by a row of the table of transitions, taken by the side that row
    /// names, with the effect that row has. Refused if the table does not allow it.
    /// Only the instance moves it on otherwise, when it lets running requests lapse.
    /// </summary>
    /// <param name="effect">
    /// Brings about what the row says, or refuses with an outcome other than <see cref="TransitionOutcome.Done"/>,
    /// having changed nothing; the request then stays as it was.
    /// </param>
    private async Task<TransitionOutcome> TransitionAsync(Guid userId, Guid requestId, RequestTransition transition, Func<Request, Task<TransitionOutcome>> effect)
    {
        var (outcome, events) = await unitOfWork.InTransactionAsync(async () =>
        {
            if (await requests.FindAsync(requestId) is not { } request || request.SideOf(userId) is not { } side)
            {
                return (TransitionOutcome.NotFound, NoEvents);
            }

            if (!transition.IsAllowed(request.State, side))
            {
                return (TransitionOutcome.NotAllowed, NoEvents);
            }

            if (await effect(request) is not TransitionOutcome.Done and var refused)
            {
                return (refused, NoEvents);
            }

            var entered = await EnterAsync(request, transition.To, side);
            await requests.SaveChangesAsync();
            return (TransitionOutcome.Done, entered);
        });
        await DeliverAsync(events);
        return outcome;
    }

    private static readonly IReadOnlyList<RequestEvent> NoEvents = [];

    /// <summary>
    /// What every new state of a request comes with, the first one included: it becomes unread for every side
    /// that did not bring it about, and the same change is to be reported to each of them for push delivery.
    /// Whatever else every change brings about belongs here too, so that none goes without it.
    /// </summary>
    /// <param name="by">
    /// The side that brought the change about; null for the instance on its own, which leaves it unread for both.
    /// A lapsed request names nobody, even when a side's doing brought it about.
    /// </param>
    /// <returns>The events to deliver once the change is kept.</returns>
    private async Task<IReadOnlyList<RequestEvent>> EnterAsync(Request request, RequestState state, Party? by)
    {
        request.State = state;
        request.ChangedAt = clock.GetUtcNow();

        var userName = by is { } changer && state != RequestState.Lapsed ? (await accounts.FindAsync(request.UserOn(changer)))?.UserName : null;
        var events = new List<RequestEvent>();
        foreach (var recipient in new[] { Party.Owner, Party.Requester }.Where(side => side != by))
        {
            request.MarkUnreadBy(recipient, true);
            events.Add(new RequestEvent(
                request.UserOn(recipient), request.Id, state, userName, request.Manufacturer, request.Material, request.ColorName));
        }

        return events;
    }

    /// <summary>Hands the events to push delivery, after the change they report is kept.</summary>
    internal async Task DeliverAsync(IReadOnlyList<RequestEvent> events)
    {
        foreach (var requestEvent in events)
        {
            await push.DeliverAsync(requestEvent);
        }
    }

    private static void SetReply(Request request, string? reply) => request.Reply = TrimmedOrNull(reply);

    private async Task<Dictionary<Guid, string>> UserNamesAsync(Guid userId) =>
        (await accounts.ListFriendsAsync(userId)).ToDictionary(friend => friend.Id, friend => friend.UserName);

    private static RequestView View(Request request, Party side, Dictionary<Guid, string> names)
    {
        // Only a deleted account is missing among the friends.
        return new RequestView(request, side, names.GetValueOrDefault(request.OtherThan(side)));
    }

    private static string? TrimmedOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
