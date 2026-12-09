using System.Runtime.CompilerServices;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts.Additional;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Repositories;
using MeridianHost.Application.SearchSessions.Execute.Repositories;

namespace MeridianHost.Application.SearchSessions.Execute.Streaming;

/// <summary>
/// Replays persisted findings and the current status, then continues with live events.
/// </summary>
public sealed class SearchSessionStream(
    ISearchSessionRepository repository,
    ISearchSessionBroadcaster broadcaster) : ISearchSessionStream
{
    public async IAsyncEnumerable<SearchSessionEvent> ReadAsync(
        Guid sessionId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Subscribe first: events published while the snapshot is loading are buffered, not lost.
        await using var subscription = new LiveEventSubscription(broadcaster, sessionId, cancellationToken);

        var sessionResult = await repository.GetByIdAsync(sessionId, true, cancellationToken);

        if (sessionResult.IsFailure)
            throw new SearchSessionNotFoundException(sessionId);

        var emittedFindings = new HashSet<Guid>();
        var startedSent = false;

        foreach (var searchSessionEvent in SearchSessionSnapshot.Create(sessionResult.Value))
        {
            if (searchSessionEvent is SessionStartedEvent)
                startedSent = true;

            if (searchSessionEvent is FindingDiscoveredEvent finding)
                emittedFindings.Add(finding.FindingId);

            yield return searchSessionEvent;

            if (searchSessionEvent is SessionFinishedEvent)
                yield break;
        }

        await foreach (var searchSessionEvent in subscription.ReadAllAsync(cancellationToken))
        {
            if (searchSessionEvent is SessionStartedEvent && startedSent)
                continue;

            if (searchSessionEvent is FindingDiscoveredEvent discovered && !emittedFindings.Add(discovered.FindingId))
                continue;

            if (searchSessionEvent is SessionStartedEvent)
                startedSent = true;

            yield return searchSessionEvent;

            if (searchSessionEvent is SessionFinishedEvent)
                yield break;
        }
    }
}
