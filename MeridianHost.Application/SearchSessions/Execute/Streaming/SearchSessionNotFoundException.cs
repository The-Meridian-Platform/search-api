namespace MeridianHost.Application.SearchSessions.Execute.Streaming;

public sealed class SearchSessionNotFoundException(Guid sessionId)
    : Exception($"Search session {sessionId} was not found")
{
    public Guid SessionId { get; } = sessionId;
}
