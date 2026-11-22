using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Nft.Contracts;

public sealed class TonNftResponse
{
    [JsonPropertyName("nft_items")]
    public List<TonNftItemDto>? NftItems { get; set; }
}
