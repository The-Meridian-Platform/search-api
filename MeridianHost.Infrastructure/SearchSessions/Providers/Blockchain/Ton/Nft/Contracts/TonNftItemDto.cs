using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Nft.Contracts;

public sealed class TonNftItemDto
{
    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;

    [JsonPropertyName("collection")]
    public TonNftCollectionDto? Collection { get; set; }

    [JsonPropertyName("metadata")]
    public TonNftMetadataDto? Metadata { get; set; }

    [JsonPropertyName("trust")]
    public string Trust { get; set; } = "none";
}
