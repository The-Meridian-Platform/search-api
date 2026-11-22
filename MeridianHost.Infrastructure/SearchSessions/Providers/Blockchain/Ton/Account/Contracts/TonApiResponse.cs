using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Account.Contracts;

public sealed class TonApiResponse
{
    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;

    [JsonPropertyName("balance")]
    public long Balance { get; set; }

    [JsonPropertyName("last_activity")]
    public long? LastActivity { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("is_scam")]
    public bool IsScam { get; set; }

    [JsonPropertyName("is_wallet")]
    public bool IsWallet { get; set; }

    [JsonPropertyName("interfaces")]
    public List<string>? Interfaces { get; set; }
}
