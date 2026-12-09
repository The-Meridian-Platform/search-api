using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts.Additional;

namespace MeridianHost.Api.Grpc.Mapping;

public static class SearchStreamResponseMapper
{
    public static SearchStreamResponse ToResponse(this SearchSessionEvent searchSessionEvent)
    {
        var response = new SearchStreamResponse
        {
            SessionId = searchSessionEvent.SessionId.ToString()
        };

        switch (searchSessionEvent)
        {
            case SessionStartedEvent started:
                response.SessionStarted = new SessionStartedPayload
                {
                    TargetValue = started.TargetValue,
                    StartedAt = started.StartedAt.ToString("O")
                };
                break;

            case FindingDiscoveredEvent finding:
                response.FindingDiscovered = new FindingDiscoveredPayload
                {
                    FindingId = finding.FindingId.ToString(),
                    ProviderKey = finding.ProviderKey,
                    Type = finding.Type,
                    DataJson = finding.DataJson,
                    CreatedAt = finding.CreatedAt.ToString("O")
                };
                break;

            case SessionFinishedEvent finished:
                response.SessionFinished = new SessionFinishedPayload
                {
                    Status = finished.Status,
                    FinishedAt = finished.FinishedAt.ToString("O"),
                    TotalFindings = finished.TotalFindings
                };
                break;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(searchSessionEvent),
                    searchSessionEvent,
                    "Unknown search session event");
        }

        return response;
    }
}
