using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Nft.Contracts;

public sealed class TonNftCollectionDto
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}
