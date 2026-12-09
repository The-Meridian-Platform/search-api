using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts.Additional;
using MeridianHost.Domain.SearchFindings;
using MeridianHost.Domain.SearchSessions;

namespace MeridianHost.Infrastructure.SearchSessions.Workers.Execution;

public static class SearchSessionEvents
{
    public static SessionStartedEvent Started(SearchSession session)
        => new(
            session.Id,
            session.Target.Value,
            session.StartedAt!.Value);

    public static FindingDiscoveredEvent FindingDiscovered(SearchFinding finding, string providerKey)
        => new(
            finding.SearchSessionId,
            finding.Id,
            providerKey,
            finding.Type,
            finding.DataJson,
            finding.CreatedAt);

    public static SessionFinishedEvent Finished(SearchSession session)
        => new(
            session.Id,
            session.SearchStatus.ToString(),
            session.Findings.Count,
            session.FinishedAt ?? DateTimeOffset.UtcNow);
}
