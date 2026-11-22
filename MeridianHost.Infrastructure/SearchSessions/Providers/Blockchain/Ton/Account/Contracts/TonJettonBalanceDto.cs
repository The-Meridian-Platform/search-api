using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Account.Contracts;

public sealed class TonJettonBalanceDto
{
    [JsonPropertyName("balance")]
    public string Balance { get; set; } = "0";

    [JsonPropertyName("jetton")]
    public TonJettonInfoDto? Jetton { get; set; }
}
