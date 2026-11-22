using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using MeridianHost.Application.SearchSessions.Execute.Providers;
using MeridianHost.Application.SearchSessions.Execute.Providers.Contracts;
using MeridianHost.Domain.SearchTargets;
using MeridianHost.Domain.SearchTargets.Enum;
using MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain;
using MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain.Enum;
using MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Nft.Contracts;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Nft;

public class TonNftSearchProvider(HttpClient client) : ISearchProvider
{
    private readonly HttpClient _client = client;

    public string Key { get; } = "blockchain-ton-nft";

    public bool CanHandle(SearchTarget target)
    {
        if (target.TargetType != SearchTargetType.BlockchainAddress)
            return false;

        var network = BlockchainAddress.DetectNetwork(target.Value);
        return network == BlockchainType.Ton;
    }

    public async IAsyncEnumerable<RawSearchFinding> ReadAllAsync(
        SearchTarget target,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var address = target.Value.Trim();
        var nfts = await FetchNftsAsync(address, cancellationToken);

        foreach (var item in nfts)
        {
            var finding = MapToFinding(item);
            if (finding != null)
            {
                yield return new RawSearchFinding("ton_nft_record", JsonSerializer.Serialize(finding));
            }
        }
    }

    private async Task<List<TonNftItemDto>> FetchNftsAsync(string address, CancellationToken ct)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://tonapi.io/v2/accounts/{address}/nfts?limit=25");
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Meridian-Platform", "1.0"));

            using var response = await _client.SendAsync(request, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
                return [];

            var result = await response.Content.ReadFromJsonAsync<TonNftResponse>(timeoutCts.Token);
            return result?.NftItems ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static TonNftFinding? MapToFinding(TonNftItemDto item)
    {
        if (string.Equals(item.Trust, "blacklist", StringComparison.OrdinalIgnoreCase))
            return null;

        var rawName = item.Metadata?.Name ?? "Unnamed NFT";
        var collection = item.Collection?.Name ?? "Standalone NFT";
        var (category, identifier) = ClassifyNft(rawName, collection);

        return new TonNftFinding
        {
            ItemAddress = item.Address,
            Name = rawName,
            CollectionName = collection,
            NftCategory = category,
            ExtractedIdentifier = identifier,
            ImageUrl = item.Metadata?.Image,
            Description = item.Metadata?.Description
        };
    }

    private static (string Category, string? Identifier) ClassifyNft(string name, string collection)
    {
        if (collection.Contains("Telegram Usernames", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith(".t.me", StringComparison.OrdinalIgnoreCase))
        {
            var cleanNick = name.Replace(".t.me", string.Empty).TrimStart('@');
            return ("TelegramUsername", cleanNick);
        }

        if (collection.Contains("Anonymous Telegram Numbers", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("+888", StringComparison.OrdinalIgnoreCase))
        {
            var cleanPhone = name.Replace(" ", string.Empty);
            return ("AnonymousNumber", cleanPhone);
        }

        if (collection.Contains("TON DNS Domains", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith(".ton", StringComparison.OrdinalIgnoreCase))
        {
            return ("TonDns", name);
        }

        if (collection.Contains("Surge Boards", StringComparison.OrdinalIgnoreCase) ||
            collection.Contains("Gifts", StringComparison.OrdinalIgnoreCase))
        {
            return ("TelegramGift", name);
        }

        return ("GenericNft", null);
    }
}
