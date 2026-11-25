using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Funding.Contracts;

public sealed class TonInMsgDto
{
    [JsonPropertyName("value")]
    public long Value { get; set; }

    [JsonPropertyName("created_at")]
    public long CreatedAt { get; set; }

    [JsonPropertyName("source")]
    public TonAccountRefDto? Source { get; set; }

    [JsonPropertyName("decoded_body")]
    public TonDecodedBodyDto? DecodedBody { get; set; }
}
