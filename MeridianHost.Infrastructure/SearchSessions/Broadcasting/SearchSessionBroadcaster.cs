using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts.Additional;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Repositories;
using Microsoft.Extensions.Logging;

namespace MeridianHost.Infrastructure.SearchSessions.Broadcasting;

/// <summary>
/// In-memory fan-out of live session events. Slow subscribers are disconnected instead of
/// slowing down the search; they can reconnect and receive a fresh snapshot.
/// </summary>
public class SearchSessionBroadcaster(
    BroadcastOptions options,
    ILogger<SearchSessionBroadcaster> logger) : ISearchSessionBroadcaster
{
    private readonly ConcurrentDictionary<Guid, SubscriberCollection> _subscribers = new();

    public ValueTask PublishAsync(
        SearchSessionEvent searchSessionEvent,
        CancellationToken cancellationToken = default)
    {
        if (!_subscribers.TryGetValue(searchSessionEvent.SessionId, out var subscribers))
            return ValueTask.CompletedTask;

        var isFinal = searchSessionEvent is SessionFinishedEvent;

        foreach (var channel in subscribers.Snapshot())
        {
            if (!channel.TryPublish(searchSessionEvent))
            {
                logger.LogWarning(
                    "Subscriber of session {SessionId} fell behind and was disconnected; reconnect to get a snapshot",
                    searchSessionEvent.SessionId);

                channel.Complete();
                subscribers.Remove(channel);
                continue;
            }

            if (isFinal)
                channel.Complete();
        }

        if (isFinal)
            _subscribers.TryRemove(searchSessionEvent.SessionId, out _);

        return ValueTask.CompletedTask;
    }

    public async IAsyncEnumerable<SearchSessionEvent> SubscribeAsync(
        Guid sessionId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var subscribers = _subscribers.GetOrAdd(sessionId, _ => new SubscriberCollection());
        var channel = subscribers.Add(options.SubscriberBufferSize);

        try
        {
            await foreach (var searchSessionEvent in channel.ReadAllAsync(cancellationToken))
                yield return searchSessionEvent;
        }
        finally
        {
            subscribers.Remove(channel);

            if (subscribers.IsEmpty &&
                _subscribers.TryGetValue(sessionId, out var current) &&
                ReferenceEquals(current, subscribers))
            {
                _subscribers.TryRemove(sessionId, out _);
            }
        }
    }
}
