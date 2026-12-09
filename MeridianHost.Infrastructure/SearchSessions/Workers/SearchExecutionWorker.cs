using MeridianHost.Application.SearchSessions.Execute.Queue;
using MeridianHost.Application.SearchSessions.Execute.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MeridianHost.Infrastructure.SearchSessions.Workers;

/// <summary>
/// Reads search sessions from the work queue and processes them with bounded parallelism.
/// </summary>
public class SearchExecutionWorker(
    IServiceScopeFactory scopeFactory,
    ISearchWorkQueue queue,
    SearchSessionProcessor processor,
    SearchExecutionOptions options,
    ILogger<SearchExecutionWorker> logger) : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly ISearchWorkQueue _queue = queue;
    private readonly SearchSessionProcessor _processor = processor;
    private readonly SearchExecutionOptions _options = options;
    private readonly ILogger<SearchExecutionWorker> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Search execution worker is starting. Max degree of parallelism: {MaxDegreeOfParallelism}",
            _options.MaxDegreeOfParallelism);

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = _options.MaxDegreeOfParallelism,
            CancellationToken = stoppingToken
        };

        await Parallel.ForEachAsync(
            _queue.ReadAllAsync(stoppingToken),
            parallelOptions,
            async (searchSessionId, cancellationToken) =>
                await ProcessSearchSessionAsync(searchSessionId, cancellationToken));
    }

    private async Task ProcessSearchSessionAsync(Guid searchSessionId, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<ISearchSessionRepository>();

            var sessionResult = await repository.GetByIdAsync(searchSessionId, false, cancellationToken);

            if (sessionResult.IsFailure)
            {
                _logger.LogWarning("Session {SearchSessionId} not found", searchSessionId);
                return;
            }

            await _processor.ProcessAsync(sessionResult.Value, repository, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown: the session processor finalizes its own state.
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Critical error while processing search session {SearchSessionId}",
                searchSessionId);
        }
    }
}
