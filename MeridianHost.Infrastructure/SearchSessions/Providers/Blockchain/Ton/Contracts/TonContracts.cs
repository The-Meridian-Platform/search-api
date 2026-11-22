using System.Text.Json.Serialization;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Contracts;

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

public sealed class TonJettonsResponse
{
    [JsonPropertyName("balances")]
    public List<TonJettonBalanceDto>? Balances { get; set; }
}

public sealed class TonJettonBalanceDto
{
    [JsonPropertyName("balance")]
    public string Balance { get; set; } = "0";

    [JsonPropertyName("jetton")]
    public TonJettonInfoDto? Jetton { get; set; }
}

public sealed class TonJettonInfoDto
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("symbol")]
    public string Symbol { get; set; } = string.Empty;

    [JsonPropertyName("decimals")]
    public int Decimals { get; set; }

    [JsonPropertyName("verification")]
    public string Verification { get; set; } = "none";
}

public sealed class TonAccountFinding
{
    public string Address { get; set; } = string.Empty;
    public double TonBalance { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Label { get; set; }
    public bool IsScam { get; set; }
    public bool IsWallet { get; set; }
    public string WalletVersion { get; set; } = "Unknown";
    public DateTimeOffset? LastActivityUtc { get; set; }
    public List<TonJettonSummary> TopJettons { get; set; } = [];
}

public sealed class TonJettonSummary
{
    public string Symbol { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double Balance { get; set; }
    public bool IsVerified { get; set; }
}
