using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Funding.Contracts;

public sealed class TonDecodedBodyDto
{
    [JsonPropertyName("text")]
    public string? Text { get; set; }
}
