using CSharpFunctionalExtensions;
using MeridianHost.Application.SearchSessions.Execute.Repositories;
using MeridianHost.Domain.SearchFindings;

namespace MeridianHost.Infrastructure.SearchSessions.Workers.Execution;

/// <summary>
/// Buffers findings for a single session and persists them in batches.
/// </summary>
public sealed class SearchFindingsWriter(
    ISearchSessionRepository repository,
    int batchSize)
{
    private readonly ISearchSessionRepository _repository = repository;
    private readonly int _batchSize = batchSize;
    private readonly List<SearchFinding> _pending = new(batchSize);

    public async Task AddAsync(SearchFinding finding, CancellationToken cancellationToken)
    {
        _pending.Add(finding);

        if (_pending.Count >= _batchSize)
            await FlushAsync(cancellationToken);
    }

    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        var result = await TryFlushAsync(cancellationToken);

        if (result.IsFailure)
            throw new InvalidOperationException($"Failed to persist search findings: {result.Error}");
    }

    public async Task<Result> TryFlushAsync(CancellationToken cancellationToken)
    {
        if (_pending.Count == 0)
            return Result.Success();

        var result = await _repository.AddFindingAsync(_pending, cancellationToken);

        if (result.IsSuccess)
            _pending.Clear();

        return result;
    }
}
