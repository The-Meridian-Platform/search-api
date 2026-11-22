using System.Globalization;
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
using MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Account.Contracts;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Ton.Account;

public class TonAccountSearchProvider(HttpClient client) : ISearchProvider
{
    private readonly HttpClient _client = client;

    public string Key { get; } = "blockchain-ton-account";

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

        var accountTask = FetchAccountAsync(address, cancellationToken);
        var jettonsTask = FetchJettonsAsync(address, cancellationToken);

        await Task.WhenAll(accountTask, jettonsTask);

        var account = accountTask.Result;
        if (account is null)
            yield break;

        var finding = new TonAccountFinding
        {
            Address = address,
            TonBalance = Math.Round(account.Balance / 1_000_000_000.0, 4),
            Status = account.Status,
            Label = account.Name,
            IsScam = account.IsScam,
            IsWallet = account.IsWallet,
            WalletVersion = account.Interfaces?.FirstOrDefault(i => i.StartsWith("wallet", StringComparison.OrdinalIgnoreCase)) ?? "Contract",
            LastActivityUtc = account.LastActivity.HasValue ? DateTimeOffset.FromUnixTimeSeconds(account.LastActivity.Value) : null,
            TopJettons = jettonsTask.Result
        };

        yield return new RawSearchFinding("ton_account_record", JsonSerializer.Serialize(finding));
    }

    private async Task<TonApiResponse?> FetchAccountAsync(string address, CancellationToken ct)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://tonapi.io/v2/accounts/{address}");
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Meridian-Platform", "1.0"));

            using var response = await _client.SendAsync(request, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content.ReadFromJsonAsync<TonApiResponse>(timeoutCts.Token);
        }
        catch
        {
            return null;
        }
    }

    private async Task<List<TonJettonSummary>> FetchJettonsAsync(string address, CancellationToken ct)
    {
        var list = new List<TonJettonSummary>();
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://tonapi.io/v2/accounts/{address}/jettons");
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Meridian-Platform", "1.0"));

            using var response = await _client.SendAsync(request, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
                return list;

            var result = await response.Content.ReadFromJsonAsync<TonJettonsResponse>(timeoutCts.Token);
            if (result?.Balances is null)
                return list;

            foreach (var item in result.Balances)
            {
                if (item.Jetton is null || string.IsNullOrWhiteSpace(item.Jetton.Symbol))
                    continue;

                if (!double.TryParse(item.Balance, NumberStyles.Float, CultureInfo.InvariantCulture, out var rawAmount))
                    continue;

                var divisor = Math.Pow(10, item.Jetton.Decimals);
                var normalizedAmount = divisor > 0 ? rawAmount / divisor : rawAmount;

                if (normalizedAmount <= 0.0001)
                    continue;

                var isVerified = string.Equals(item.Jetton.Verification, "whitelist", StringComparison.OrdinalIgnoreCase);

                list.Add(new TonJettonSummary
                {
                    Symbol = item.Jetton.Symbol,
                    Name = item.Jetton.Name,
                    Balance = Math.Round(normalizedAmount, 4),
                    IsVerified = isVerified
                });
            }

            return list.OrderByDescending(j => j.IsVerified).ThenByDescending(j => j.Balance).Take(10).ToList();
        }
        catch
        {
            return list;
        }
    }
}
