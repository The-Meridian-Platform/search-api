using System.Threading.Channels;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Repositories;

namespace MeridianHost.Application.SearchSessions.Execute.Streaming;

/// <summary>
/// Subscribes to live events before the snapshot is loaded and buffers them,
/// so nothing published while the snapshot is being read is lost.
/// </summary>
internal sealed class LiveEventSubscription : IAsyncDisposable
{
    private readonly CancellationTokenSource _cts;
    private readonly Channel<SearchSessionEvent> _buffer;
    private readonly Task _pump;

    public LiveEventSubscription(
        ISearchSessionBroadcaster broadcaster,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _buffer = Channel.CreateUnbounded<SearchSessionEvent>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = true
        });

        _pump = Task.Run(
            () => PumpAsync(broadcaster, sessionId, _cts.Token),
            CancellationToken.None);
    }

    public IAsyncEnumerable<SearchSessionEvent> ReadAllAsync(CancellationToken cancellationToken)
        => _buffer.Reader.ReadAllAsync(cancellationToken);

    private async Task PumpAsync(
        ISearchSessionBroadcaster broadcaster,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var searchSessionEvent in broadcaster.SubscribeAsync(sessionId, cancellationToken))
                await _buffer.Writer.WriteAsync(searchSessionEvent, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // The consumer stopped reading; nothing else to do.
        }
        finally
        {
            _buffer.Writer.TryComplete();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();

        try
        {
            await _pump;
        }
        catch (Exception)
        {
            // The pump already logs its own failures; disposal must not throw.
        }

        _cts.Dispose();
    }
}
