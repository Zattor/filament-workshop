using System.Collections.Concurrent;
using FilamentWorkshop.Core.Requests;

namespace FilamentWorkshop.Tests.Support;

/// <summary>Stands in for push delivery and keeps every event the instance reported for it, in order.</summary>
public sealed class RecordedPushes : IPushDelivery
{
    private readonly ConcurrentQueue<RequestEvent> _events = new();

    public IReadOnlyList<RequestEvent> Events => [.. _events];

    public Task DeliverAsync(RequestEvent requestEvent)
    {
        _events.Enqueue(requestEvent);
        return Task.CompletedTask;
    }
}
