using System.Runtime.CompilerServices;
using System.Text.Json;
using MeridianHost.Application.SearchSessions.Execute.Providers;
using MeridianHost.Application.SearchSessions.Execute.Providers.Contracts;
using MeridianHost.Domain.SearchTargets;
using MeridianHost.Domain.SearchTargets.Enum;
using MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain;
using MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Detector.Contracts;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Detector;

public class BlockchainNetworkDetectorProvider(HttpClient client) : ISearchProvider
{
    private readonly HttpClient _client = client;

    public string Key { get; } = "blockchain-network-detector";

    public bool CanHandle(SearchTarget target)
        => target.TargetType == SearchTargetType.BlockchainAddress;

    public async IAsyncEnumerable<RawSearchFinding> ReadAllAsync(
        SearchTarget target,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var address = target.Value.Trim();
        var networkType = BlockchainAddress.DetectNetwork(address);

        if (networkType is null)
            yield break;

        var definition = BlockchainRegistry.GetDefinition(networkType.Value);
        if (definition is null)
            yield break;

        var finding = new BlockchainNetworkFinding
        {
            Address = address,
            Network = definition.DisplayName,
            AddressFormat = definition.FormatDetector(address),
            ExplorerUrl = string.Format(definition.ExplorerUrlTemplate, address),
            SupportedChains = [.. definition.SupportedChains],
            Description = definition.Description
        };

        yield return new RawSearchFinding("blockchain_network_record", JsonSerializer.Serialize(finding));

        await Task.CompletedTask;
    }
}
