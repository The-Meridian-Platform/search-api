using Grpc.Core;
using MeridianHost.Api.Grpc.Mapping;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Contracts.Additional;
using MeridianHost.Application.SearchSessions.Execute.Streaming;

namespace MeridianHost.Api.Grpc.Realisations;

public class SearchStreamGrpcService(
    ISearchSessionStream sessionStream,
    ILogger<SearchStreamGrpcService> logger) : SearchStreamService.SearchStreamServiceBase
{
    private readonly ISearchSessionStream _sessionStream = sessionStream;
    private readonly ILogger<SearchStreamGrpcService> _logger = logger;

    public override async Task SubscribeToSession(
        SubscribeSessionRequest request,
        IServerStreamWriter<SearchStreamResponse> responseStream,
        ServerCallContext context)
    {
        if (!Guid.TryParse(request.SessionId, out var sessionId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "SessionId is not valid"));

        _logger.LogInformation("Client subscribed to gRPC session stream {SessionId}", sessionId);

        var finished = false;

        try
        {
            await foreach (var searchSessionEvent in _sessionStream.ReadAsync(sessionId, context.CancellationToken))
            {
                await responseStream.WriteAsync(searchSessionEvent.ToResponse());

                if (searchSessionEvent is SessionFinishedEvent)
                {
                    finished = true;
                    break;
                }
            }
        }
        catch (SearchSessionNotFoundException)
        {
            throw new RpcException(new Status(StatusCode.NotFound, $"Session {sessionId} was not found"));
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Client disconnected from session {SessionId}", sessionId);
            return;
        }

        if (!finished)
        {
            throw new RpcException(new Status(
                StatusCode.Aborted,
                "The stream ended before the session finished. Reconnect to receive the full snapshot."));
        }

        _logger.LogInformation("gRPC stream for session {SessionId} completed", sessionId);
    }
}
