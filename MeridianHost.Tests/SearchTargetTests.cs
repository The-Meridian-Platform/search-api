using MeridianHost.Domain.SearchTargets;
using MeridianHost.Domain.SearchTargets.Enum;

namespace MeridianHost.Tests;

public class SearchTargetTests
{
    [Theory]
    [InlineData("john_doe", SearchTargetType.Username)]
    [InlineData("alice2024", SearchTargetType.Username)]
    [InlineData("abcdefghijkmnopqrstuvwxyzABCDEFG", SearchTargetType.Username)]
    [InlineData("11111111111111111111111111111111", SearchTargetType.Username)] // short Solana key stays a username by default
    [InlineData("test@example.com", SearchTargetType.Email)]
    [InlineData("example.com", SearchTargetType.Domain)]
    [InlineData("8.8.8.8", SearchTargetType.IpAddress)]
    [InlineData("2001:4860:4860::8888", SearchTargetType.IpAddress)]
    [InlineData("+79991234567", SearchTargetType.PhoneNumber)]
    [InlineData("79991234567", SearchTargetType.PhoneNumber)]
    [InlineData("1BoatSLRHtKNngkdXEeobR76b53LETtpyT", SearchTargetType.BlockchainAddress)]
    [InlineData("0x52908400098527886E0F7030069857D2E4169EE7", SearchTargetType.BlockchainAddress)]
    [InlineData("So11111111111111111111111111111111111111112", SearchTargetType.BlockchainAddress)]
    public void Create_AutoDetectsTargetType(string value, SearchTargetType expected)
    {
        var result = SearchTarget.Create(value, null);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error : "Unexpected failure");
        Assert.Equal(expected, result.Value.TargetType);
    }

    [Fact]
    public void Create_ExplicitBlockchainType_RejectsUsername()
    {
        var result = SearchTarget.Create(
            "abcdefghijkmnopqrstuvwxyzABCDEFG",
            SearchTargetType.BlockchainAddress);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public void Create_ExplicitBlockchainType_AcceptsShortSolanaKey()
    {
        var result = SearchTarget.Create(
            "11111111111111111111111111111111",
            SearchTargetType.BlockchainAddress);

        Assert.True(result.IsSuccess);
        Assert.Equal(SearchTargetType.BlockchainAddress, result.Value.TargetType);
    }

    [Fact]
    public void Create_ExplicitUsernameType_KeepsAddressLikeValueAsUsername()
    {
        var result = SearchTarget.Create(
            "So11111111111111111111111111111111111111112",
            SearchTargetType.Username);

        Assert.True(result.IsSuccess);
        Assert.Equal(SearchTargetType.Username, result.Value.TargetType);
    }
}
