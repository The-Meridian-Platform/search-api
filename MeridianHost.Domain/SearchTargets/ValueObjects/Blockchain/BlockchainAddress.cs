using System.Text.RegularExpressions;
using CSharpFunctionalExtensions;
using MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain.Enum;

namespace MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain;

public readonly partial struct BlockchainAddress : IEquatable<BlockchainAddress>
{
    public string Value { get; }
    public BlockchainType Network { get; }

    private BlockchainAddress(string value, BlockchainType network)
    {
        Value = value;
        Network = network;
    }

    public static Result<BlockchainAddress> Create(string rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return Result.Failure<BlockchainAddress>("Blockchain address cannot be empty.");

        var normalized = rawValue.Trim();
        var network = DetectNetwork(normalized);

        if (network is null)
            return Result.Failure<BlockchainAddress>("Unsupported or invalid blockchain address format.");

        return Result.Success(new BlockchainAddress(normalized, network.Value));
    }

    public static BlockchainAddress Load(string value, BlockchainType network)
        => new BlockchainAddress(value, network);

    public static bool TryParse(string value, out BlockchainAddress address)
    {
        var result = Create(value);
        if (result.IsSuccess)
        {
            address = result.Value;
            return true;
        }

        address = default;
        return false;
    }

    public static BlockchainType? DetectNetwork(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        if (EvmRegex().IsMatch(address))
            return BlockchainType.Ethereum;

        if (TonUserFriendlyRegex().IsMatch(address) || TonRawRegex().IsMatch(address))
            return BlockchainType.Ton;

        if (BtcSegwitRegex().IsMatch(address) || BtcLegacyRegex().IsMatch(address))
            return BlockchainType.Bitcoin;

        if (TronRegex().IsMatch(address))
            return BlockchainType.Tron;

        if (LitecoinRegex().IsMatch(address))
            return BlockchainType.Litecoin;

        if (DogecoinRegex().IsMatch(address))
            return BlockchainType.Dogecoin;

        if (RippleRegex().IsMatch(address))
            return BlockchainType.Xrp;

        if (CosmosRegex().IsMatch(address))
            return BlockchainType.Cosmos;

        if (PolkadotRegex().IsMatch(address))
            return BlockchainType.Polkadot;

        if (SolanaRegex().IsMatch(address))
            return BlockchainType.Solana;

        return null;
    }

    public bool Equals(BlockchainAddress other)
        => string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase) && Network == other.Network;

    public override bool Equals(object? obj)
        => obj is BlockchainAddress other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(Value), Network);

    public static bool operator ==(BlockchainAddress left, BlockchainAddress right)
        => left.Equals(right);

    public static bool operator !=(BlockchainAddress left, BlockchainAddress right)
        => !left.Equals(right);

    public override string ToString()
        => Value;

    [GeneratedRegex(@"^0x[a-fA-F0-9]{40}$", RegexOptions.Compiled)]
    private static partial Regex EvmRegex();

    [GeneratedRegex(@"^(EQ|UQ)[a-zA-Z0-9_\-]{46}$", RegexOptions.Compiled)]
    private static partial Regex TonUserFriendlyRegex();

    [GeneratedRegex(@"^-?[0-9]:[a-fA-F0-9]{64}$", RegexOptions.Compiled)]
    private static partial Regex TonRawRegex();

    [GeneratedRegex(@"^(bc1|[13])[a-zA-HJ-NP-Z0-9]{25,62}$", RegexOptions.Compiled)]
    private static partial Regex BtcLegacyRegex();

    [GeneratedRegex(@"^bc1[qpzry9x8gf2tvdw0s3jn54khce6mua7l]{38,59}$", RegexOptions.Compiled)]
    private static partial Regex BtcSegwitRegex();

    [GeneratedRegex(@"^T[1-9A-HJ-NP-Za-km-z]{33}$", RegexOptions.Compiled)]
    private static partial Regex TronRegex();

    [GeneratedRegex(@"^(L|M|ltc1)[a-km-zA-HJ-NP-Z1-9]{26,43}$", RegexOptions.Compiled)]
    private static partial Regex LitecoinRegex();

    [GeneratedRegex(@"^D{1}[5-9A-HJ-NP-U]{1}[1-9A-HJ-NP-Za-km-z]{32}$", RegexOptions.Compiled)]
    private static partial Regex DogecoinRegex();

    [GeneratedRegex(@"^r[0-9a-zA-Z]{24,34}$", RegexOptions.Compiled)]
    private static partial Regex RippleRegex();

    [GeneratedRegex(@"^cosmos1[a-z0-9]{38}$", RegexOptions.Compiled)]
    private static partial Regex CosmosRegex();

    [GeneratedRegex(@"^1[0-9a-zA-Z]{47}$", RegexOptions.Compiled)]
    private static partial Regex PolkadotRegex();

    [GeneratedRegex(@"^[1-9A-HJ-NP-Za-km-z]{32,44}$", RegexOptions.Compiled)]
    private static partial Regex SolanaRegex();
}
