using System.Threading.Channels;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts;

namespace MeridianHost.Infrastructure.SearchSessions.Broadcasting;

/// <summary>
/// Bounded mailbox for a single subscriber. Never blocks the search pipeline:
/// when the subscriber is too slow, the write fails and the subscription is dropped.
/// </summary>
internal sealed class SubscriberChannel
{
    private readonly Channel<SearchSessionEvent> _channel;

    public SubscriberChannel(int bufferSize)
    {
        _channel = Channel.CreateBounded<SearchSessionEvent>(new BoundedChannelOptions(bufferSize)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait
        });
    }

    public bool TryPublish(SearchSessionEvent searchSessionEvent)
        => _channel.Writer.TryWrite(searchSessionEvent);

    public void Complete() => _channel.Writer.TryComplete();

    public IAsyncEnumerable<SearchSessionEvent> ReadAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);
}
