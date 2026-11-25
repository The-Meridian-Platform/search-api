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
using MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Bitcoin.Account.Contracts;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Bitcoin.Account;

public class BitcoinAccountSearchProvider(HttpClient client) : ISearchProvider
{
    private readonly HttpClient _client = client;

    public string Key { get; } = "blockchain-bitcoin-account";

    public bool CanHandle(SearchTarget target)
    {
        if (target.TargetType != SearchTargetType.BlockchainAddress)
            return false;

        var network = BlockchainAddress.DetectNetwork(target.Value);
        return network == BlockchainType.Bitcoin;
    }

    public async IAsyncEnumerable<RawSearchFinding> ReadAllAsync(
        SearchTarget target,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var address = target.Value.Trim();
        var finding = await FetchAccountAsync(address, cancellationToken);

        if (finding != null)
        {
            yield return new RawSearchFinding("bitcoin_account_record", JsonSerializer.Serialize(finding));
        }
    }

    private async Task<BitcoinAccountFinding?> FetchAccountAsync(string address, CancellationToken ct)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"https://blockstream.info/api/address/{address}");

            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Meridian-Platform", "1.0"));

            using var response = await _client.SendAsync(request, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
                return null;

            var result = await response.Content.ReadFromJsonAsync<BitcoinAddressResponse>(timeoutCts.Token);
            if (result?.ChainStats is null)
                return null;

            var stats = result.ChainStats;
            var mempool = result.MempoolStats;

            var fundedSats = stats.FundedTxoSum + (mempool?.FundedTxoSum ?? 0);
            var spentSats = stats.SpentTxoSum + (mempool?.SpentTxoSum ?? 0);
            var balanceSats = Math.Max(0, fundedSats - spentSats);
            var txCount = stats.TxCount + (mempool?.TxCount ?? 0);
            var unspentCount = Math.Max(0, stats.FundedTxoCount - stats.SpentTxoCount);

            return new BitcoinAccountFinding
            {
                Address = address,
                BalanceSatoshis = balanceSats,
                BalanceBtc = Math.Round(balanceSats / 100_000_000.0, 8),
                TotalReceivedBtc = Math.Round(fundedSats / 100_000_000.0, 8),
                TotalSentBtc = Math.Round(spentSats / 100_000_000.0, 8),
                TransactionCount = txCount,
                UnspentOutputCount = unspentCount
            };
        }
        catch
        {
            return null;
        }
    }
}
