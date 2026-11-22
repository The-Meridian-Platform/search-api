using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Account.Contracts;

public sealed class TonJettonsResponse
{
    [JsonPropertyName("balances")]
    public List<TonJettonBalanceDto>? Balances { get; set; }
}
