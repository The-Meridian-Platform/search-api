using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts;

namespace MeridianHost.Application.SearchSessions.Execute.Streaming;

/// <summary>
/// Delivers the full history of a session followed by live updates, so a late subscriber
/// sees the same picture as one that connected before the search started.
/// </summary>
public interface ISearchSessionStream
{
    IAsyncEnumerable<SearchSessionEvent> ReadAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);
}
