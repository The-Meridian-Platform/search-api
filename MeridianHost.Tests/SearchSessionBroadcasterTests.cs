using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts.Additional;
using MeridianHost.Infrastructure.SearchSessions.Broadcasting;
using Microsoft.Extensions.Logging.Abstractions;

namespace MeridianHost.Tests;

public class SearchSessionBroadcasterTests
{
    [Fact]
    public async Task PublishAsync_DeliversEventToSubscriber()
    {
        var broadcaster = CreateBroadcaster(bufferSize: 4);
        var sessionId = Guid.NewGuid();
        var startedAt = DateTimeOffset.UtcNow;

        await using var enumerator = broadcaster.SubscribeAsync(sessionId).GetAsyncEnumerator();

        var moveNext = enumerator.MoveNextAsync();
        await broadcaster.PublishAsync(new SessionStartedEvent(sessionId, "example.com", startedAt));

        Assert.True(await moveNext);

        var started = Assert.IsType<SessionStartedEvent>(enumerator.Current);
        Assert.Equal("example.com", started.TargetValue);
        Assert.Equal(startedAt, started.StartedAt);
    }

    [Fact]
    public async Task PublishAsync_CompletesSubscriptionAfterSessionFinished()
    {
        var broadcaster = CreateBroadcaster(bufferSize: 4);
        var sessionId = Guid.NewGuid();

        await using var enumerator = broadcaster.SubscribeAsync(sessionId).GetAsyncEnumerator();

        var first = enumerator.MoveNextAsync();
        await broadcaster.PublishAsync(new SessionStartedEvent(sessionId, "example.com", DateTimeOffset.UtcNow));
        Assert.True(await first);

        var second = enumerator.MoveNextAsync();
        await broadcaster.PublishAsync(
            new SessionFinishedEvent(sessionId, "Completed", 0, DateTimeOffset.UtcNow));

        Assert.True(await second);
        Assert.IsType<SessionFinishedEvent>(enumerator.Current);
        Assert.False(await enumerator.MoveNextAsync());
    }

    [Fact]
    public async Task PublishAsync_DisconnectsSlowSubscriberInsteadOfBlocking()
    {
        var broadcaster = CreateBroadcaster(bufferSize: 2);
        var sessionId = Guid.NewGuid();

        await using var enumerator = broadcaster.SubscribeAsync(sessionId).GetAsyncEnumerator();

        var pending = enumerator.MoveNextAsync();
        await broadcaster.PublishAsync(new SessionStartedEvent(sessionId, "example.com", DateTimeOffset.UtcNow));
        Assert.True(await pending);

        // The subscriber does not read, so the buffer fills up and the next write disconnects it.
        await broadcaster.PublishAsync(CreateFinding(sessionId, Guid.NewGuid(), "first"));
        await broadcaster.PublishAsync(CreateFinding(sessionId, Guid.NewGuid(), "second"));
        await broadcaster.PublishAsync(CreateFinding(sessionId, Guid.NewGuid(), "dropped"));

        var received = 0;

        while (await enumerator.MoveNextAsync())
            received++;

        Assert.Equal(2, received);
    }

    [Fact]
    public async Task PublishAsync_WithoutSubscribers_DoesNotThrow()
    {
        var broadcaster = CreateBroadcaster(bufferSize: 4);

        await broadcaster.PublishAsync(
            new SessionFinishedEvent(Guid.NewGuid(), "Completed", 0, DateTimeOffset.UtcNow));
    }

    private static SearchSessionBroadcaster CreateBroadcaster(int bufferSize)
        => new(
            new BroadcastOptions { SubscriberBufferSize = bufferSize },
            NullLogger<SearchSessionBroadcaster>.Instance);

    private static FindingDiscoveredEvent CreateFinding(Guid sessionId, Guid findingId, string dataJson)
        => new(sessionId, findingId, "test", "test_record", dataJson, DateTimeOffset.UtcNow);
}
