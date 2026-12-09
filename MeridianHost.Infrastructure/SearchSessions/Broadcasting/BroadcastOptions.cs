namespace MeridianHost.Infrastructure.SearchSessions.Broadcasting;

public sealed record BroadcastOptions
{
    /// <summary>
    /// How many events a single subscriber may lag behind before it is disconnected.
    /// </summary>
    public int SubscriberBufferSize { get; init; } = 256;
}
