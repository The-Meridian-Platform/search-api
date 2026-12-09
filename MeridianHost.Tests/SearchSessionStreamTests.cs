using CSharpFunctionalExtensions;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts.Additional;
using MeridianHost.Application.SearchSessions.Execute.Repositories;
using MeridianHost.Application.SearchSessions.Execute.Streaming;
using MeridianHost.Domain.SearchFindings;
using MeridianHost.Domain.SearchSessions;
using MeridianHost.Domain.SearchTargets;
using MeridianHost.Domain.SearchTargets.Enum;
using MeridianHost.Infrastructure.SearchSessions.Broadcasting;
using Microsoft.Extensions.Logging.Abstractions;

namespace MeridianHost.Tests;

public class SearchSessionStreamTests
{
    [Fact]
    public async Task ReadAsync_ReplaysSnapshotOfFinishedSession()
    {
        var session = SearchSession.Create(SearchTarget.Create("example.com", SearchTargetType.Domain).Value).Value;
        session.Start();
        session.AddFinding(CreateFinding(session.Id, "provider-a"));
        session.AddFinding(CreateFinding(session.Id, "provider-b"));
        session.Finish();

        var stream = CreateStream(new FakeRepository(session));

        var events = await CollectAsync(stream.ReadAsync(session.Id), TimeSpan.FromSeconds(5));

        Assert.IsType<SessionStartedEvent>(events[0]);
        Assert.Equal(2, events.OfType<FindingDiscoveredEvent>().Count());

        var finished = Assert.IsType<SessionFinishedEvent>(events[^1]);
        Assert.Equal("Completed", finished.Status);
        Assert.Equal(2, finished.TotalFindings);
        Assert.Equal(4, events.Count);
    }

    [Fact]
    public async Task ReadAsync_ThrowsWhenSessionDoesNotExist()
    {
        var session = SearchSession.Create(SearchTarget.Create("example.com", SearchTargetType.Domain).Value).Value;
        var stream = CreateStream(new FakeRepository(session));

        await Assert.ThrowsAsync<SearchSessionNotFoundException>(
            async () => await CollectAsync(stream.ReadAsync(Guid.NewGuid()), TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task ReadAsync_DeliversLiveEventsToLateSubscriber()
    {
        var session = SearchSession.Create(SearchTarget.Create("example.com", SearchTargetType.Domain).Value).Value;
        var repository = new FakeRepository(session) { Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var broadcaster = CreateBroadcaster();
        var stream = new SearchSessionStream(repository, broadcaster);
        var findingId = Guid.NewGuid();

        var consumer = CollectInBackground(stream.ReadAsync(session.Id));

        // The stream subscribes before loading the snapshot, so these events must not be lost.
        await repository.GetByIdCalled.Task;
        await broadcaster.PublishAsync(new SessionStartedEvent(session.Id, "example.com", DateTimeOffset.UtcNow));
        await broadcaster.PublishAsync(
            new FindingDiscoveredEvent(session.Id, findingId, "provider", "test_record", "{}", DateTimeOffset.UtcNow));
        await broadcaster.PublishAsync(
            new SessionFinishedEvent(session.Id, "Completed", 1, DateTimeOffset.UtcNow));

        repository.Gate.SetResult();

        var events = await consumer;

        Assert.Equal(3, events.Count);
        Assert.IsType<SessionStartedEvent>(events[0]);
        Assert.Equal(findingId, Assert.IsType<FindingDiscoveredEvent>(events[1]).FindingId);
        Assert.IsType<SessionFinishedEvent>(events[^1]);
    }

    [Fact]
    public async Task ReadAsync_DoesNotDuplicateFindingsBetweenSnapshotAndLiveEvents()
    {
        var session = SearchSession.Create(SearchTarget.Create("example.com", SearchTargetType.Domain).Value).Value;
        session.Start();

        var finding = CreateFinding(session.Id, "provider");
        session.AddFinding(finding);

        var repository = new FakeRepository(session) { Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };
        var broadcaster = CreateBroadcaster();
        var stream = new SearchSessionStream(repository, broadcaster);

        var consumer = CollectInBackground(stream.ReadAsync(session.Id));

        await repository.GetByIdCalled.Task;

        // The same finding is published live while the snapshot is still being read.
        await broadcaster.PublishAsync(
            new FindingDiscoveredEvent(
                session.Id,
                finding.Id,
                finding.ProviderKey,
                finding.Type,
                finding.DataJson,
                finding.CreatedAt));
        await broadcaster.PublishAsync(
            new SessionFinishedEvent(session.Id, "Completed", 1, DateTimeOffset.UtcNow));

        repository.Gate.SetResult();

        var events = await consumer;

        Assert.Single(events.OfType<FindingDiscoveredEvent>());
        Assert.Single(events.OfType<SessionStartedEvent>());
        Assert.Single(events.OfType<SessionFinishedEvent>());
        Assert.Equal(3, events.Count);
    }

    private static SearchSessionStream CreateStream(ISearchSessionRepository repository)
        => new(repository, CreateBroadcaster());

    private static SearchSessionBroadcaster CreateBroadcaster()
        => new(
            new BroadcastOptions { SubscriberBufferSize = 16 },
            NullLogger<SearchSessionBroadcaster>.Instance);

    private static SearchFinding CreateFinding(Guid sessionId, string providerKey)
    {
        var result = SearchFinding.Create(sessionId, providerKey, "test_record", "{}");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<List<SearchSessionEvent>> CollectInBackground(
        IAsyncEnumerable<SearchSessionEvent> source)
        => await CollectAsync(source, TimeSpan.FromSeconds(5));

    private static async Task<List<SearchSessionEvent>> CollectAsync(
        IAsyncEnumerable<SearchSessionEvent> source,
        TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        var events = new List<SearchSessionEvent>();

        await foreach (var searchSessionEvent in source.WithCancellation(cancellation.Token))
            events.Add(searchSessionEvent);

        return events;
    }

    private sealed class FakeRepository(SearchSession session) : ISearchSessionRepository
    {
        public TaskCompletionSource GetByIdCalled { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource? Gate { get; init; }

        public async Task<Result<SearchSession>> GetByIdAsync(
            Guid id,
            bool includeFindings,
            CancellationToken cancellationToken)
        {
            GetByIdCalled.TrySetResult();

            if (Gate is not null)
                await Gate.Task.WaitAsync(cancellationToken);

            return id == session.Id
                ? Result.Success(session)
                : Result.Failure<SearchSession>("Not found");
        }

        public Task<Result> AddAsync(SearchSession searchSession, CancellationToken cancellationToken)
            => Task.FromResult(Result.Success());

        public Task<Result> AddFindingAsync(
            IEnumerable<SearchFinding> searchFinding,
            CancellationToken cancellationToken)
            => Task.FromResult(Result.Success());

        public Task<Result<List<SearchSession>>> GetAllAsync(bool includeFindings, CancellationToken cancellationToken)
            => Task.FromResult(Result.Success(new List<SearchSession>()));

        public Task<Result> UpdateAsync(SearchSession searchSession, CancellationToken cancellationToken)
            => Task.FromResult(Result.Success());

        public Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult(Result.Success());
    }
}
