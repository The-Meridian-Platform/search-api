using System.Runtime.CompilerServices;
using System.Threading.Channels;
using MeridianHost.Application.SearchSessions.Execute.Providers;
using MeridianHost.Application.SearchSessions.Execute.Providers.Contracts;
using MeridianHost.Domain.SearchTargets;
using Microsoft.Extensions.Logging;

namespace MeridianHost.Infrastructure.SearchSessions.Workers.Execution;

/// <summary>
/// Runs matching providers concurrently and exposes their findings as a single async stream.
/// </summary>
public sealed class SearchProviderFanOut(
    IEnumerable<ISearchProvider> providers,
    ILogger<SearchProviderFanOut> logger)
{
    private readonly ISearchProvider[] _providers = providers.ToArray();
    private readonly ILogger<SearchProviderFanOut> _logger = logger;

    public IReadOnlyList<ISearchProvider> Resolve(SearchTarget target)
    {
        var matchedProviders = new List<ISearchProvider>();

        foreach (var provider in _providers)
        {
            try
            {
                if (provider.CanHandle(target))
                    matchedProviders.Add(provider);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Provider {Key} failed while checking target", provider.Key);
            }
        }

        return matchedProviders;
    }

    public async IAsyncEnumerable<ProviderFinding> RunAsync(
        SearchTarget target,
        IReadOnlyList<ISearchProvider> providers,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = Channel.CreateUnbounded<ProviderFinding>(
            new UnboundedChannelOptions
            {
                SingleWriter = false,
                SingleReader = true
            });

        var producersTask = Task.Run(async () =>
        {
            var tasks = providers
                .Select(provider => RunProviderAsync(provider, target, channel.Writer, cancellationToken));

            try
            {
                await Task.WhenAll(tasks);
            }
            finally
            {
                channel.Writer.TryComplete();
            }
        }, cancellationToken);

        try
        {
            await foreach (var finding in channel.Reader.ReadAllAsync(cancellationToken))
                yield return finding;
        }
        finally
        {
            try
            {
                await producersTask;
            }
            catch (OperationCanceledException)
            {
                // The session was cancelled or timed out; the caller finalizes it.
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to wait for provider tasks");
            }
        }
    }

    private async Task RunProviderAsync(
        ISearchProvider provider,
        SearchTarget target,
        ChannelWriter<ProviderFinding> writer,
        CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Provider launched: {Key}", provider.Key);

            await foreach (var finding in provider.ReadAllAsync(target, cancellationToken))
                await writer.WriteAsync(new ProviderFinding(provider.Key, finding), cancellationToken);

            _logger.LogInformation("Provider finished: {Key}", provider.Key);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug("Provider {Key} cancelled", provider.Key);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Provider {Key} failed with exception", provider.Key);
        }
    }
}
