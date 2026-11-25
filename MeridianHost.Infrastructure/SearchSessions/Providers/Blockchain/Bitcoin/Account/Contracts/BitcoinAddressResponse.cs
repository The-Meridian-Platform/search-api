using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Bitcoin.Account.Contracts;

public sealed class BitcoinAddressResponse
{
    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;

    [JsonPropertyName("chain_stats")]
    public BitcoinChainStatsDto? ChainStats { get; set; }

    [JsonPropertyName("mempool_stats")]
    public BitcoinChainStatsDto? MempoolStats { get; set; }
}
