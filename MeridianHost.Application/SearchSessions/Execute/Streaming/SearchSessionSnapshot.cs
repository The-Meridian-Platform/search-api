using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts.Additional;
using MeridianHost.Domain.SearchSessions;
using MeridianHost.Domain.SearchSessions.Enum;

namespace MeridianHost.Application.SearchSessions.Execute.Streaming;

/// <summary>
/// Converts the persisted state of a session into the same events a live subscriber would have seen.
/// </summary>
internal static class SearchSessionSnapshot
{
    public static IEnumerable<SearchSessionEvent> Create(SearchSession session)
    {
        if (session.StartedAt is not null)
            yield return new SessionStartedEvent(session.Id, session.Target.Value, session.StartedAt.Value);

        foreach (var finding in session.Findings)
        {
            yield return new FindingDiscoveredEvent(
                session.Id,
                finding.Id,
                finding.ProviderKey,
                finding.Type,
                finding.DataJson,
                finding.CreatedAt);
        }

        if (session.SearchStatus is Status.Completed or Status.Failed or Status.Cancelled)
        {
            yield return new SessionFinishedEvent(
                session.Id,
                session.SearchStatus.ToString(),
                session.Findings.Count,
                session.FinishedAt ?? DateTimeOffset.UtcNow);
        }
    }
}
