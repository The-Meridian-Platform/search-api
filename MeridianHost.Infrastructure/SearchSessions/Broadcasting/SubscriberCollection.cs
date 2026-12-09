namespace MeridianHost.Infrastructure.SearchSessions.Broadcasting;

/// <summary>
/// Thread-safe list of subscribers for a single session.
/// </summary>
internal sealed class SubscriberCollection
{
    private readonly List<SubscriberChannel> _channels = [];
    private readonly Lock _sync = new();

    public bool IsEmpty
    {
        get
        {
            lock (_sync)
                return _channels.Count == 0;
        }
    }

    public SubscriberChannel Add(int bufferSize)
    {
        var channel = new SubscriberChannel(bufferSize);

        lock (_sync)
            _channels.Add(channel);

        return channel;
    }

    public void Remove(SubscriberChannel channel)
    {
        lock (_sync)
            _channels.Remove(channel);
    }

    public SubscriberChannel[] Snapshot()
    {
        lock (_sync)
            return [.. _channels];
    }
}
