using System.Runtime.CompilerServices;
using CSharpFunctionalExtensions;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts.Additional;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Repositories;
using MeridianHost.Application.SearchSessions.Execute.Providers;
using MeridianHost.Application.SearchSessions.Execute.Providers.Contracts;
using MeridianHost.Application.SearchSessions.Execute.Repositories;
using MeridianHost.Domain.SearchFindings;
using MeridianHost.Domain.SearchSessions;
using MeridianHost.Domain.SearchSessions.Enum;
using MeridianHost.Domain.SearchTargets;
using MeridianHost.Domain.SearchTargets.Enum;
using MeridianHost.Infrastructure.SearchSessions.Workers;
using MeridianHost.Infrastructure.SearchSessions.Workers.Execution;
using Microsoft.Extensions.Logging.Abstractions;

namespace MeridianHost.Tests;

public class SearchSessionProcessorTests
{
    [Fact]
    public async Task ProcessAsync_PersistsFindingsInBatchesAndCompletes()
    {
        var repository = new InMemorySearchSessionRepository();
        var broadcaster = new RecordingBroadcaster();
        var provider = new FakeProvider(
            "test",
            Enumerable.Range(0, 5)
                .Select(index => new RawSearchFinding("test_record", $"{{\"index\":{index}}}"))
                .ToArray());

        var processor = CreateProcessor(
            [provider],
            broadcaster,
            new SearchExecutionOptions { FindingsBatchSize = 2 });

        var session = CreateSession();

        await processor.ProcessAsync(session, repository, CancellationToken.None);

        Assert.Equal(Status.Completed, session.SearchStatus);
        Assert.Equal(5, repository.Findings.Count);
        Assert.Equal(3, repository.AddFindingCalls); // 2 + 2 + 1

        var finished = Assert.IsType<SessionFinishedEvent>(broadcaster.Events[^1]);
        Assert.Equal(nameof(Status.Completed), finished.Status);
        Assert.Equal(5, finished.TotalFindings);
        Assert.Equal(5, broadcaster.Events.OfType<FindingDiscoveredEvent>().Count());
    }

    [Fact]
    public async Task ProcessAsync_ContinuesWhenOneProviderFails()
    {
        var repository = new InMemorySearchSessionRepository();
        var broadcaster = new RecordingBroadcaster();

        var processor = CreateProcessor(
            [new FailingProvider(), new FakeProvider("ok", new RawSearchFinding("ok_record", "{}"))],
            broadcaster,
            new SearchExecutionOptions { FindingsBatchSize = 10 });

        var session = CreateSession();

        await processor.ProcessAsync(session, repository, CancellationToken.None);

        Assert.Equal(Status.Completed, session.SearchStatus);
        Assert.Equal(2, repository.Findings.Count); // "before_failure" + "ok_record"
        Assert.Single(repository.Findings, finding => finding.ProviderKey == "failing");
    }

    [Fact]
    public async Task ProcessAsync_MarksSessionFailedWhenPersistenceFails()
    {
        var repository = new InMemorySearchSessionRepository { FailAddFindings = true };
        var broadcaster = new RecordingBroadcaster();

        var processor = CreateProcessor(
            [new FakeProvider("test", new RawSearchFinding("test_record", "{}"))],
            broadcaster,
            new SearchExecutionOptions { FindingsBatchSize = 1 });

        var session = CreateSession();

        await processor.ProcessAsync(session, repository, CancellationToken.None);

        Assert.Equal(Status.Failed, session.SearchStatus);

        var finished = Assert.IsType<SessionFinishedEvent>(broadcaster.Events[^1]);
        Assert.Equal(nameof(Status.Failed), finished.Status);

        Assert.True(repository.AddFindingCalls >= 2); // batch attempt + finalize attempt
        Assert.Empty(repository.Findings);
    }

    [Fact]
    public async Task ProcessAsync_MarksSessionFailedWhenStatusUpdateFails()
    {
        var repository = new InMemorySearchSessionRepository { FailUpdate = true };
        var broadcaster = new RecordingBroadcaster();
        var processor = CreateProcessor([new FakeProvider("test")], broadcaster, new SearchExecutionOptions());

        var session = CreateSession();

        await processor.ProcessAsync(session, repository, CancellationToken.None);

        Assert.Equal(Status.Failed, session.SearchStatus);

        var finished = Assert.IsType<SessionFinishedEvent>(broadcaster.Events[^1]);
        Assert.Equal(nameof(Status.Failed), finished.Status);
    }

    [Fact]
    public async Task ProcessAsync_MarksSessionCancelledWhenHostStops()
    {
        var repository = new InMemorySearchSessionRepository();
        var broadcaster = new RecordingBroadcaster();
        var processor = CreateProcessor([new FakeProvider("test")], broadcaster, new SearchExecutionOptions());

        var session = CreateSession();

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await processor.ProcessAsync(session, repository, cancellation.Token);

        Assert.Equal(Status.Cancelled, session.SearchStatus);

        var finished = Assert.IsType<SessionFinishedEvent>(broadcaster.Events[^1]);
        Assert.Equal(nameof(Status.Cancelled), finished.Status);
    }

    [Fact]
    public async Task ProcessAsync_MarksSessionFailedOnTimeout()
    {
        var repository = new InMemorySearchSessionRepository();
        var broadcaster = new RecordingBroadcaster();

        var processor = CreateProcessor(
            [new HangingProvider()],
            broadcaster,
            new SearchExecutionOptions { SessionTimeout = TimeSpan.FromMilliseconds(50) });

        var session = CreateSession();

        await processor.ProcessAsync(session, repository, CancellationToken.None);

        Assert.Equal(Status.Failed, session.SearchStatus);

        var finished = Assert.IsType<SessionFinishedEvent>(broadcaster.Events[^1]);
        Assert.Equal(nameof(Status.Failed), finished.Status);
    }

    [Fact]
    public async Task ProcessAsync_SkipsProviderWhoseCanHandleThrows()
    {
        var repository = new InMemorySearchSessionRepository();
        var broadcaster = new RecordingBroadcaster();

        var processor = CreateProcessor(
            [new ThrowingCanHandleProvider(), new FakeProvider("ok", new RawSearchFinding("ok_record", "{}"))],
            broadcaster,
            new SearchExecutionOptions());

        var session = CreateSession();

        await processor.ProcessAsync(session, repository, CancellationToken.None);

        Assert.Equal(Status.Completed, session.SearchStatus);
        Assert.Single(repository.Findings);
        Assert.Equal("ok", repository.Findings[0].ProviderKey);
    }

    [Fact]
    public async Task ProcessAsync_CompletesSessionWithoutProviders()
    {
        var repository = new InMemorySearchSessionRepository();
        var broadcaster = new RecordingBroadcaster();
        var processor = CreateProcessor([], broadcaster, new SearchExecutionOptions());

        var session = CreateSession();

        await processor.ProcessAsync(session, repository, CancellationToken.None);

        Assert.Equal(Status.Completed, session.SearchStatus);
        Assert.Empty(repository.Findings);

        var finished = Assert.IsType<SessionFinishedEvent>(broadcaster.Events[^1]);
        Assert.Equal(0, finished.TotalFindings);
    }

    private static SearchSessionProcessor CreateProcessor(
        ISearchProvider[] providers,
        ISearchSessionBroadcaster broadcaster,
        SearchExecutionOptions options)
    {
        var fanOut = new SearchProviderFanOut(
            providers,
            NullLogger<SearchProviderFanOut>.Instance);

        var finalizer = new SearchSessionFinalizer(
            broadcaster,
            NullLogger<SearchSessionFinalizer>.Instance);

        return new SearchSessionProcessor(
            fanOut,
            finalizer,
            broadcaster,
            options,
            NullLogger<SearchSessionProcessor>.Instance);
    }

    private static SearchSession CreateSession()
    {
        var target = SearchTarget.Create("example.com", SearchTargetType.Domain);
        Assert.True(target.IsSuccess);

        var session = SearchSession.Create(target.Value);
        Assert.True(session.IsSuccess);

        return session.Value;
    }

    private sealed class FakeProvider(string key, params RawSearchFinding[] findings) : ISearchProvider
    {
        public string Key { get; } = key;

        public bool CanHandle(SearchTarget target) => true;

        public async IAsyncEnumerable<RawSearchFinding> ReadAllAsync(
            SearchTarget target,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var finding in findings)
            {
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();
                yield return finding;
            }
        }
    }

    private sealed class FailingProvider : ISearchProvider
    {
        public string Key => "failing";

        public bool CanHandle(SearchTarget target) => true;

        public async IAsyncEnumerable<RawSearchFinding> ReadAllAsync(
            SearchTarget target,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            yield return new RawSearchFinding("before_failure", "{}");

            await Task.Yield();
            throw new InvalidOperationException("Provider failed");
        }
    }

    private sealed class HangingProvider : ISearchProvider
    {
        public string Key => "hanging";

        public bool CanHandle(SearchTarget target) => true;

        public async IAsyncEnumerable<RawSearchFinding> ReadAllAsync(
            SearchTarget target,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            yield break;
        }
    }

    private sealed class ThrowingCanHandleProvider : ISearchProvider
    {
        public string Key => "throwing-can-handle";

        public bool CanHandle(SearchTarget target)
            => throw new InvalidOperationException("CanHandle failed");

        public async IAsyncEnumerable<RawSearchFinding> ReadAllAsync(
            SearchTarget target,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class RecordingBroadcaster : ISearchSessionBroadcaster
    {
        public List<SearchSessionEvent> Events { get; } = [];

        public ValueTask PublishAsync(
            SearchSessionEvent searchSessionEvent,
            CancellationToken cancellationToken = default)
        {
            Events.Add(searchSessionEvent);
            return ValueTask.CompletedTask;
        }

        public async IAsyncEnumerable<SearchSessionEvent> SubscribeAsync(
            Guid sessionId,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class InMemorySearchSessionRepository : ISearchSessionRepository
    {
        public List<SearchFinding> Findings { get; } = [];

        public int AddFindingCalls { get; private set; }

        public bool FailAddFindings { get; init; }

        public bool FailUpdate { get; init; }

        public Task<Result> AddAsync(SearchSession searchSession, CancellationToken cancellationToken)
            => Task.FromResult(Result.Success());

        public Task<Result> AddFindingAsync(
            IEnumerable<SearchFinding> searchFinding,
            CancellationToken cancellationToken)
        {
            AddFindingCalls++;

            if (FailAddFindings)
                return Task.FromResult(Result.Failure("Database is unavailable"));

            Findings.AddRange(searchFinding);
            return Task.FromResult(Result.Success());
        }

        public Task<Result<SearchSession>> GetByIdAsync(
            Guid id,
            bool includeFindings,
            CancellationToken cancellationToken)
            => Task.FromResult(Result.Failure<SearchSession>("Not found"));

        public Task<Result<List<SearchSession>>> GetAllAsync(
            bool includeFindings,
            CancellationToken cancellationToken)
            => Task.FromResult(Result.Success(new List<SearchSession>()));

        public Task<Result> UpdateAsync(SearchSession searchSession, CancellationToken cancellationToken)
            => Task.FromResult(FailUpdate ? Result.Failure("Database is unavailable") : Result.Success());

        public Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult(Result.Success());
    }
}
