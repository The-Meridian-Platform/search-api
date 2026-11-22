namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Account.Contracts;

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
