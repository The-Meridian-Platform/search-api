using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Repositories;
using MeridianHost.Application.SearchSessions.Execute.Repositories;
using MeridianHost.Domain.SearchSessions;
using MeridianHost.Domain.SearchSessions.Enum;
using Microsoft.Extensions.Logging;

namespace MeridianHost.Infrastructure.SearchSessions.Workers.Execution;

/// <summary>
/// Completes a session normally or finalizes it after cancellation / failure.
/// </summary>
public sealed class SearchSessionFinalizer(
    ISearchSessionBroadcaster broadcaster,
    ILogger<SearchSessionFinalizer> logger)
{
    private readonly ISearchSessionBroadcaster _broadcaster = broadcaster;
    private readonly ILogger<SearchSessionFinalizer> _logger = logger;

    public async Task CompleteAsync(
        SearchSession session,
        ISearchSessionRepository repository,
        SearchFindingsWriter writer,
        CancellationToken cancellationToken)
    {
        await writer.FlushAsync(cancellationToken);

        session.Finish();

        var updateResult = await repository.UpdateAsync(session, cancellationToken);
        if (updateResult.IsFailure)
            throw new InvalidOperationException(
                $"Failed to persist the completed search session: {updateResult.Error}");

        await _broadcaster.PublishAsync(SearchSessionEvents.Finished(session), cancellationToken);
    }

    public async Task FailAsync(
        SearchSession session,
        ISearchSessionRepository repository,
        SearchFindingsWriter writer,
        bool cancelled)
    {
        if (session.SearchStatus is not (Status.Completed or Status.Cancelled or Status.Failed))
        {
            if (cancelled)
                session.Cancel();
            else
                session.Fail();
        }

        try
        {
            var flushResult = await writer.TryFlushAsync(CancellationToken.None);

            if (flushResult.IsFailure)
                _logger.LogWarning(
                    "Failed to persist pending findings for session {SessionId}: {Error}",
                    session.Id,
                    flushResult.Error);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to persist pending findings. Session: {SessionId}", session.Id);
        }

        try
        {
            var updateResult = await repository.UpdateAsync(session, CancellationToken.None);

            if (updateResult.IsFailure)
                _logger.LogWarning(
                    "Failed to update session {SessionId}: {Error}",
                    session.Id,
                    updateResult.Error);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to update failed session. Session: {SessionId}", session.Id);
        }

        try
        {
            await _broadcaster.PublishAsync(SearchSessionEvents.Finished(session), CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to publish session finished event. Session: {SessionId}", session.Id);
        }
    }
}
