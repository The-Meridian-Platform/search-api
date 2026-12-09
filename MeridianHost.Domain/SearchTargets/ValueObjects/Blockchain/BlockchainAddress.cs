using CSharpFunctionalExtensions;
using MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain.Enum;

namespace MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain;

public readonly struct BlockchainAddress : IEquatable<BlockchainAddress>
{
    public string Value { get; }
    public BlockchainType Network { get; }

    private BlockchainAddress(string value, BlockchainType network)
    {
        Value = value;
        Network = network;
    }

    /// <param name="rawValue">Address to validate.</param>
    /// <param name="allowAmbiguousFormats">
    /// When the caller explicitly selected the blockchain target type, short Base58 values
    /// (for example Solana keys with leading zero bytes) may be accepted even though they
    /// could also be a username. Auto-detection keeps this disabled.
    /// </param>
    public static Result<BlockchainAddress> Create(string rawValue, bool allowAmbiguousFormats = false)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return Result.Failure<BlockchainAddress>("Blockchain address cannot be empty.");

        var normalized = rawValue.Trim();
        var network = DetectNetwork(normalized, allowAmbiguousFormats);

        if (network is null)
            return Result.Failure<BlockchainAddress>("Unsupported or invalid blockchain address format.");

        return Result.Success(new BlockchainAddress(normalized, network.Value));
    }

    public static BlockchainAddress Load(string value, BlockchainType network)
        => new BlockchainAddress(value, network);

    public static bool TryParse(string value, out BlockchainAddress address)
        => TryParse(value, false, out address);

    public static bool TryParse(string value, bool allowAmbiguousFormats, out BlockchainAddress address)
    {
        var result = Create(value, allowAmbiguousFormats);
        if (result.IsSuccess)
        {
            address = result.Value;
            return true;
        }

        address = default;
        return false;
    }

    public static BlockchainType? DetectNetwork(string address, bool allowAmbiguousFormats = false)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        var value = address.Trim();

        // Order matters: the most specific formats are checked first.
        if (BlockchainAddressCodec.IsEthereum(value))
            return BlockchainType.Ethereum;

        if (BlockchainAddressCodec.IsTon(value))
            return BlockchainType.Ton;

        if (BlockchainAddressCodec.IsBitcoin(value))
            return BlockchainType.Bitcoin;

        if (BlockchainAddressCodec.IsTron(value))
            return BlockchainType.Tron;

        if (BlockchainAddressCodec.IsLitecoin(value))
            return BlockchainType.Litecoin;

        if (BlockchainAddressCodec.IsDogecoin(value))
            return BlockchainType.Dogecoin;

        if (BlockchainAddressCodec.IsXrp(value))
            return BlockchainType.Xrp;

        if (BlockchainAddressCodec.IsCosmos(value))
            return BlockchainType.Cosmos;

        if (BlockchainAddressCodec.IsPolkadot(value))
            return BlockchainType.Polkadot;

        if (BlockchainAddressCodec.IsSolana(value, allowAmbiguousFormats))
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
}
