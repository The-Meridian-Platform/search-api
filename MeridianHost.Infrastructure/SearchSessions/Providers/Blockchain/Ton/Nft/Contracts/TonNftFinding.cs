namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Nft.Contracts;

public sealed class TonNftFinding
{
    public string ItemAddress { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CollectionName { get; set; } = string.Empty;
    public string NftCategory { get; set; } = "GenericNft";
    public string? ExtractedIdentifier { get; set; }
    public string? ImageUrl { get; set; }
    public string? Description { get; set; }
}
