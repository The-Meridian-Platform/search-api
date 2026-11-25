using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Funding.Contracts;

public sealed class TonTransactionsResponse
{
    [JsonPropertyName("transactions")]
    public List<TonTransactionDto>? Transactions { get; set; }
}
