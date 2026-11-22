namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Account.Contracts;

public sealed class TonJettonSummary
{
    public string Symbol { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public double Balance { get; set; }
    public bool IsVerified { get; set; }
}
