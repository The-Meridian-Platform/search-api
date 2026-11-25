namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Bitcoin.Account.Contracts;

public sealed class BitcoinAccountFinding
{
    public string Address { get; set; } = string.Empty;
    public double BalanceBtc { get; set; }
    public long BalanceSatoshis { get; set; }
    public double TotalReceivedBtc { get; set; }
    public double TotalSentBtc { get; set; }
    public int TransactionCount { get; set; }
    public int UnspentOutputCount { get; set; }
}
