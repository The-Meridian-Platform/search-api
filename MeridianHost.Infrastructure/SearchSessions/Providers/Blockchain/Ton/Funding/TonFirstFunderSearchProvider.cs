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
using MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Funding.Contracts;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Funding;

public class TonFirstFunderSearchProvider(HttpClient client) : ISearchProvider
{
    private readonly HttpClient _client = client;

    public string Key { get; } = "blockchain-ton-funding";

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
        var finding = await LocateFirstFunderAsync(address, cancellationToken);

        if (finding != null)
        {
            yield return new RawSearchFinding("ton_first_funder_record", JsonSerializer.Serialize(finding));
        }
    }

    private async Task<TonFirstFunderFinding?> LocateFirstFunderAsync(string address, CancellationToken ct)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"https://tonapi.io/v2/blockchain/accounts/{address}/transactions?limit=20&sort_order=asc");

            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Meridian-Platform", "1.0"));

            using var response = await _client.SendAsync(request, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
                return null;

            var result = await response.Content.ReadFromJsonAsync<TonTransactionsResponse>(timeoutCts.Token);
            if (result?.Transactions is null || result.Transactions.Count == 0)
                return null;

            var firstFundingTx = result.Transactions.FirstOrDefault(tx =>
                tx.InMsg?.Source != null &&
                !string.IsNullOrWhiteSpace(tx.InMsg.Source.Address) &&
                tx.InMsg.Value > 0);

            if (firstFundingTx?.InMsg?.Source == null)
                return null;

            var inMsg = firstFundingTx.InMsg;
            var source = inMsg.Source!;

            return new TonFirstFunderFinding
            {
                TargetAddress = address,
                FunderAddress = source.Address,
                FunderLabel = source.Name,
                IsFunderScam = source.IsScam,
                AmountTon = Math.Round(inMsg.Value / 1_000_000_000.0, 4),
                TimestampUtc = DateTimeOffset.FromUnixTimeSeconds(firstFundingTx.Utime > 0 ? firstFundingTx.Utime : inMsg.CreatedAt),
                TransactionHash = firstFundingTx.Hash,
                Comment = inMsg.DecodedBody?.Text
            };
        }
        catch
        {
            return null;
        }
    }
}
