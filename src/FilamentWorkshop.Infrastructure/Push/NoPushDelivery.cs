using FilamentWorkshop.Core.Requests;

namespace FilamentWorkshop.Infrastructure.Push;

/// <summary>Push delivery as long as nothing is sent: every event is taken and dropped.</summary>
internal sealed class NoPushDelivery : IPushDelivery
{
    public Task DeliverAsync(RequestEvent requestEvent) => Task.CompletedTask;
}
