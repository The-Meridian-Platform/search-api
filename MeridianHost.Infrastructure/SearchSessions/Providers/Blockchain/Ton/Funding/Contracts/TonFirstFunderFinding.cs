namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Funding.Contracts;

public sealed class TonFirstFunderFinding
{
    public string TargetAddress { get; set; } = string.Empty;
    public string FunderAddress { get; set; } = string.Empty;
    public string? FunderLabel { get; set; }
    public bool IsFunderScam { get; set; }
    public double AmountTon { get; set; }
    public DateTimeOffset TimestampUtc { get; set; }
    public string TransactionHash { get; set; } = string.Empty;
    public string? Comment { get; set; }
}
