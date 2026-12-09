using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Repositories;
using MeridianHost.Application.SearchSessions.Execute.Repositories;
using MeridianHost.Domain.SearchFindings;
using MeridianHost.Domain.SearchSessions;
using MeridianHost.Infrastructure.SearchSessions.Workers.Execution;
using Microsoft.Extensions.Logging;

namespace MeridianHost.Infrastructure.SearchSessions.Workers;

/// <summary>
/// Orchestrates one search session: start, fan-out to providers, streaming and finalization.
/// </summary>
public class SearchSessionProcessor(
    SearchProviderFanOut fanOut,
    SearchSessionFinalizer finalizer,
    ISearchSessionBroadcaster broadcaster,
    SearchExecutionOptions options,
    ILogger<SearchSessionProcessor> logger)
{
    private readonly SearchProviderFanOut _fanOut = fanOut;
    private readonly SearchSessionFinalizer _finalizer = finalizer;
    private readonly ISearchSessionBroadcaster _broadcaster = broadcaster;
    private readonly SearchExecutionOptions _options = options;
    private readonly ILogger<SearchSessionProcessor> _logger = logger;

    public async Task ProcessAsync(
        SearchSession session,
        ISearchSessionRepository repository,
        CancellationToken stoppingToken)
    {
        using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        sessionCts.CancelAfter(_options.SessionTimeout);

        var cancellationToken = sessionCts.Token;
        var writer = new SearchFindingsWriter(repository, _options.FindingsBatchSize);

        try
        {
            await RunAsync(session, repository, writer, cancellationToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogWarning("Search session {SessionId} cancelled because the host is stopping", session.Id);
            await _finalizer.FailAsync(session, repository, writer, cancelled: true);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning(
                "Search session {SessionId} timed out after {Timeout}",
                session.Id,
                _options.SessionTimeout);
            await _finalizer.FailAsync(session, repository, writer, cancelled: false);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Search session {SessionId} failed", session.Id);
            await _finalizer.FailAsync(session, repository, writer, cancelled: false);
        }
    }

    private async Task RunAsync(
        SearchSession session,
        ISearchSessionRepository repository,
        SearchFindingsWriter writer,
        CancellationToken cancellationToken)
    {
        session.Start();

        await _broadcaster.PublishAsync(SearchSessionEvents.Started(session), cancellationToken);

        var updateResult = await repository.UpdateAsync(session, cancellationToken);
        if (updateResult.IsFailure)
            throw new InvalidOperationException(
                $"Failed to mark the search session as started: {updateResult.Error}");

        _logger.LogInformation(
            "Search session {SessionId} started. Target: {Target}",
            session.Id,
            session.Target.Value);

        var providers = _fanOut.Resolve(session.Target);

        if (providers.Count == 0)
        {
            _logger.LogWarning("No providers found for target. Session: {SessionId}", session.Id);
            await _finalizer.CompleteAsync(session, repository, writer, cancellationToken);
            return;
        }

        await foreach (var item in _fanOut.RunAsync(session.Target, providers, cancellationToken))
        {
            _logger.LogInformation(
                "[{Key}] found ({Type}): {Data}",
                item.ProviderKey,
                item.Finding.Type,
                item.Finding.DataJson);

            var findingResult = SearchFinding.Create(
                session.Id,
                item.ProviderKey,
                item.Finding.Type,
                item.Finding.DataJson);

            if (findingResult.IsFailure)
            {
                _logger.LogWarning("Failed to create search finding: {Error}", findingResult.Error);
                continue;
            }

            var finding = findingResult.Value;
            session.AddFinding(finding);

            await _broadcaster.PublishAsync(
                SearchSessionEvents.FindingDiscovered(finding, item.ProviderKey),
                cancellationToken);

            await writer.AddAsync(finding, cancellationToken);
        }

        // Providers may swallow cancellation, so check the deadline explicitly.
        cancellationToken.ThrowIfCancellationRequested();

        await _finalizer.CompleteAsync(session, repository, writer, cancellationToken);

        _logger.LogInformation("Search session {SessionId} successfully finished", session.Id);
    }
}
