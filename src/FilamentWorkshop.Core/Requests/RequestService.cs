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
            view = view with { OwnRemainingGrams = filament.RemainingGrams };
        }

        return view;
    }

    public Task<TransitionOutcome> AcceptAsync(Guid ownerId, Guid requestId, string? reply) =>
        TransitionAsync(ownerId, requestId, RequestTransition.Accept, Sync(request => SetReply(request, reply)));

    /// <summary>
    /// Declines an open or accepted request. The reply, or its absence, replaces one given on accepting,
    /// so that a declined request never shows the words of an acceptance.
    /// </summary>
    public Task<TransitionOutcome> DeclineAsync(Guid ownerId, Guid requestId, string? reply) =>
        TransitionAsync(ownerId, requestId, RequestTransition.Decline, Sync(request => SetReply(request, reply)));

    public Task<TransitionOutcome> WithdrawAsync(Guid requesterId, Guid requestId) =>
        TransitionAsync(requesterId, requestId, RequestTransition.Withdraw, Sync(_ => { }));

    /// <summary>
    /// Gives away part of the filament of an accepted request: the owner's remaining amount falls by it,
    /// though never below 0 g, and is then no longer unopened. Nothing enters the requester's inventory.
    /// </summary>
    /// <param name="grams">At least 1.</param>
    public async Task<TransitionOutcome> GivePartAsync(Guid ownerId, Guid requestId, int grams)
    {
        if (grams < 1)
        {
            return TransitionOutcome.InvalidAmount;
        }

        return await TransitionAsync(ownerId, requestId, RequestTransition.GivePart, async request =>
        {
            if (await OwnersFilamentAsync(request) is not { } filament)
            {
                return Effect.Refused;
            }

            var before = filament.RemainingGrams;
            filament.SetRemaining(Math.Max(0, before - grams));
            return before > 0 && filament.RemainingGrams == 0 ? Effect.UsedUp : Effect.Done;
        });
    }

    /// <summary>
    /// Gives away the whole filament of an accepted request: it moves into the requester's inventory with every
    /// detail, without their consent, and is not hidden there. Every other open or accepted request for it lapses.
    /// </summary>
    public Task<TransitionOutcome> GiveWholeAsync(Guid ownerId, Guid requestId) =>
        TransitionAsync(ownerId, requestId, RequestTransition.GiveWhole, async request =>
        {
            if (await OwnersFilamentAsync(request) is not { } filament)
            {
                return Effect.Refused;
            }

            filament.ChangeOwner(request.RequesterId);
            var lapsed = new List<RequestEvent>();
            foreach (var other in await requests.ListForFilamentAsync(filament.Id))
            {
                if (other.Id != request.Id && other.State is RequestState.Open or RequestState.Accepted)
                {
                    // The instance ends them, but the owner brought it about and so already knows.
                    lapsed.AddRange(await EnterAsync(other, RequestState.Lapsed, by: null, causedBy: Party.Owner));
                }
            }

            return new Effect(TransitionOutcome.Done, lapsed);
        });

    /// <summary>
    /// The one way a request moves on: by a row of the table of transitions, taken by the side that row
    /// names, with the effect that row has. Refused if the table does not allow it, or if the effect refuses
    /// before it changes anything.
    /// </summary>
    private async Task<TransitionOutcome> TransitionAsync(Guid userId, Guid requestId, RequestTransition transition, Func<Request, Task<Effect>> effect)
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

            var effected = await effect(request);
            if (effected.Outcome is not (TransitionOutcome.Done or TransitionOutcome.UsedUp))
            {
                return (effected.Outcome, NoEvents);
            }

            var entered = await EnterAsync(request, transition.To, side);
            await requests.SaveChangesAsync();
            return (effected.Outcome, (IReadOnlyList<RequestEvent>)[.. entered, .. effected.Events]);
        });
        await DeliverAsync(events);
        return outcome;
    }

    /// <summary>
    /// What the effect of a transition came to: done, or refused before it changed anything; with the events
    /// of further requests it moved on.
    /// </summary>
    private sealed record Effect(TransitionOutcome Outcome, IReadOnlyList<RequestEvent> Events)
    {
        public static Effect Done { get; } = new(TransitionOutcome.Done, NoEvents);

        public static Effect UsedUp { get; } = new(TransitionOutcome.UsedUp, NoEvents);

        public static Effect Refused { get; } = new(TransitionOutcome.NotAllowed, NoEvents);
    }

    private static Func<Request, Task<Effect>> Sync(Action<Request> effect) => request =>
    {
        effect(request);
        return Task.FromResult(Effect.Done);
    };

    /// <summary>The filament of the request while it still lies in the owner's inventory.</summary>
    private async Task<Filament?> OwnersFilamentAsync(Request request) =>
        request.FilamentId is { } filamentId ? await filaments.FindAsync(request.OwnerId, filamentId) : null;

    private static readonly IReadOnlyList<RequestEvent> NoEvents = [];

    /// <summary>
    /// What every new state of a request comes with, the first one included: it becomes unread for every side
    /// that did not bring it about, and the same change is to be reported to each of them for push delivery.
    /// Whatever else every change brings about belongs here too, so that none goes without it.
    /// </summary>
    /// <param name="by">The side that brought the change about; null for the instance, which leaves it unread for both.</param>
    /// <param name="causedBy">
    /// For a change by the instance: the side whose own action led to it, which so knows of it already and is
    /// left out; it is not named all the same.
    /// </param>
    /// <returns>The events to deliver once the change is kept.</returns>
    private async Task<IReadOnlyList<RequestEvent>> EnterAsync(Request request, RequestState state, Party? by, Party? causedBy = null)
    {
        request.State = state;
        request.ChangedAt = clock.GetUtcNow();

        var userName = by is { } changer ? (await accounts.FindAsync(request.UserOn(changer)))?.UserName : null;
        var events = new List<RequestEvent>();
        foreach (var recipient in new[] { Party.Owner, Party.Requester }.Where(side => side != by && side != causedBy))
        {
            request.MarkUnreadBy(recipient, true);
            events.Add(new RequestEvent(
                request.UserOn(recipient), request.Id, state, userName, request.Manufacturer, request.Material, request.ColorName));
        }

        return events;
    }

    /// <summary>Hands the events to push delivery, after the change they report is kept.</summary>
    private async Task DeliverAsync(IReadOnlyList<RequestEvent> events)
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
        return new RequestView(request, side, names.GetValueOrDefault(request.OtherThan(side), string.Empty));
    }

    private static string? TrimmedOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
