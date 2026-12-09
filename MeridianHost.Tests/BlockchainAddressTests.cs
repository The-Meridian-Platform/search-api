using MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain;
using MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain.Enum;

namespace MeridianHost.Tests;

public class BlockchainAddressTests
{
    public static IEnumerable<object[]> ValidAddresses()
    {
        yield return ["0x52908400098527886E0F7030069857D2E4169EE7", BlockchainType.Ethereum];

        yield return ["1BoatSLRHtKNngkdXEeobR76b53LETtpyT", BlockchainType.Bitcoin];
        yield return ["3J98t1WpEZ73CNmQviecrnyiWrnqRhWNLy", BlockchainType.Bitcoin];
        yield return ["bc1qar0srrr7xfkvy5l643lydnw9re59gtzzwf5mdq", BlockchainType.Bitcoin];

        yield return ["EQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAM9c", BlockchainType.Ton];
        yield return ["0:0000000000000000000000000000000000000000000000000000000000000000", BlockchainType.Ton];

        yield return ["TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6t", BlockchainType.Tron];
        yield return ["rHb9CJAWyB4rj91VRWn96DkukG4bwdtyTh", BlockchainType.Xrp];
        yield return ["So11111111111111111111111111111111111111112", BlockchainType.Solana];

        yield return [AddressFactory.Base58Check(0x30, new byte[20]), BlockchainType.Litecoin];
        yield return [AddressFactory.Base58Check(0x1E, new byte[20]), BlockchainType.Dogecoin];
        yield return [AddressFactory.Bech32("cosmos", new byte[20]), BlockchainType.Cosmos];
        yield return [AddressFactory.Base58Encode([0x00, ..Enumerable.Range(1, 32).Select(i => (byte)i), 0x00, 0x00]), BlockchainType.Polkadot];
    }

    [Theory]
    [MemberData(nameof(ValidAddresses))]
    public void DetectNetwork_ReturnsExpectedNetwork(string address, BlockchainType expected)
        => Assert.Equal(expected, BlockchainAddress.DetectNetwork(address));

    [Theory]
    [InlineData("1BoatSLRHtKNngkdXEeobR76b53LETtpyU")] // broken Base58Check checksum
    [InlineData("TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6u")] // broken Base58Check checksum
    [InlineData("bc1qar0srrr7xfkvy5l643lydnw9re59gtzzwf5mdp")] // broken Bech32 checksum
    [InlineData("abcdefghijkmnopqrstuvwxyzABCDEFG")] // 32-char username that looks like Base58
    [InlineData("O0Il-not-an-address")]
    public void DetectNetwork_RejectsInvalidOrAmbiguousValues(string address)
        => Assert.Null(BlockchainAddress.DetectNetwork(address));

    [Fact]
    public void Create_TrimsAndDetectsNetwork()
    {
        var result = BlockchainAddress.Create("  1BoatSLRHtKNngkdXEeobR76b53LETtpyT  ");

        Assert.True(result.IsSuccess);
        Assert.Equal(BlockchainType.Bitcoin, result.Value.Network);
        Assert.Equal("1BoatSLRHtKNngkdXEeobR76b53LETtpyT", result.Value.Value);
    }

    [Theory]
    [InlineData("not-an-address")]
    [InlineData("abcdefghijkmnopqrstuvwxyzABCDEFG")]
    public void Create_RejectsNonAddresses(string value)
        => Assert.True(BlockchainAddress.Create(value).IsFailure);
}
