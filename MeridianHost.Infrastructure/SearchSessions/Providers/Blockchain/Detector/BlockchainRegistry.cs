using System.Collections.Frozen;
using MeridianHost.Domain.SearchTargets.Enum;
using MeridianHost.Domain.SearchTargets.ValueObjects.Blockchain.Enum;
using MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Detector.Contracts;

namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Detector;

public static class BlockchainRegistry
{
    private static readonly FrozenDictionary<BlockchainType, BlockchainDefinition> Definitions =
        new Dictionary<BlockchainType, BlockchainDefinition>
        {
            [BlockchainType.Ton] = new(
                DisplayName: "The Open Network (TON)",
                FormatDetector: DetectTonFormat,
                ExplorerUrlTemplate: "https://tonscan.org/address/{0}",
                SupportedChains: ["TON Mainnet", "Telegram Fragment (Usernames, Virtual Numbers, Gifts)"],
                Description: "Address on The Open Network (TON). Deeply integrated with the Telegram ecosystem, Jettons (tokens), and Fragment NFT marketplace."
            ),
            [BlockchainType.Ethereum] = new(
                DisplayName: "Ethereum / EVM Compatible",
                FormatDetector: _ => "Hexadecimal 20-byte (ERC-55 / EIP-1191 Checksum)",
                ExplorerUrlTemplate: "https://etherscan.io/address/{0}",
                SupportedChains:
                [
                    "Ethereum (Mainnet)",
                    "Arbitrum One",
                    "Optimism (OP Mainnet)",
                    "Base (Coinbase L2)",
                    "BNB Smart Chain (BSC)",
                    "Polygon (PoS)",
                    "Avalanche (C-Chain)"
                ],
                Description: "Address is compatible with all EVM-based networks. May hold balances and transaction history across multiple L1 and L2 chains simultaneously."
            ),
            [BlockchainType.Bitcoin] = new(
                DisplayName: "Bitcoin (BTC)",
                FormatDetector: DetectBtcFormat,
                ExplorerUrlTemplate: "https://blockstream.info/address/{0}",
                SupportedChains: ["Bitcoin Mainnet", "Bitcoin Lightning (On-chain channel funding)"],
                Description: "Native Bitcoin network address. Tracked using the UTXO transaction model."
            ),
            [BlockchainType.Tron] = new(
                DisplayName: "Tron (TRX)",
                FormatDetector: _ => "Base58Check (21-byte with 0x41 prefix)",
                ExplorerUrlTemplate: "https://tronscan.org/#/address/{0}",
                SupportedChains: ["Tron Mainnet (TRC-20 / USDT hub)"],
                Description: "Address on the Tron network. Primary hub for USDT transactions under the TRC-20 token standard."
            ),
            [BlockchainType.Solana] = new(
                DisplayName: "Solana (SOL)",
                FormatDetector: _ => "Base58 (32-byte Ed25519 public key)",
                ExplorerUrlTemplate: "https://solscan.io/account/{0}",
                SupportedChains: ["Solana Mainnet-Beta"],
                Description: "Account address on the high-throughput Solana network (SPL tokens and programs)."
            ),
            [BlockchainType.Litecoin] = new(
                DisplayName: "Litecoin (LTC)",
                FormatDetector: _ => "Base58 / Bech32 (Legacy, P2SH, or native SegWit)",
                ExplorerUrlTemplate: "https://live.blockcypher.com/ltc/address/{0}/",
                SupportedChains: ["Litecoin Mainnet"],
                Description: "Native Litecoin network address. Script-based peer-to-peer cryptocurrency."
            ),
            [BlockchainType.Dogecoin] = new(
                DisplayName: "Dogecoin (DOGE)",
                FormatDetector: _ => "Base58 (P2PKH with D prefix)",
                ExplorerUrlTemplate: "https://dogechain.info/address/{0}",
                SupportedChains: ["Dogecoin Mainnet"],
                Description: "Native Dogecoin network address. Open-source peer-to-peer digital currency."
            ),
            [BlockchainType.Xrp] = new(
                DisplayName: "XRP Ledger (Ripple)",
                FormatDetector: _ => "Base58 (r-prefixed Ripple address)",
                ExplorerUrlTemplate: "https://xrpscan.com/account/{0}",
                SupportedChains: ["XRP Ledger"],
                Description: "Account on the XRP Ledger. Often requires a Destination Tag for centralized exchange deposits."
            ),
            [BlockchainType.Cosmos] = new(
                DisplayName: "Cosmos Hub (ATOM)",
                FormatDetector: _ => "Bech32 (cosmos1 prefix)",
                ExplorerUrlTemplate: "https://www.mintscan.io/cosmos/address/{0}",
                SupportedChains: ["Cosmos Hub (Inter-Blockchain Communication / IBC)"],
                Description: "Native Cosmos Hub account address using the IBC interoperability protocol."
            ),
            [BlockchainType.Polkadot] = new(
                DisplayName: "Polkadot (DOT)",
                FormatDetector: _ => "SS58 (Substrate address format starting with 1)",
                ExplorerUrlTemplate: "https://polkadot.subscan.io/account/{0}",
                SupportedChains: ["Polkadot Relay Chain"],
                Description: "Multi-chain relay chain address on Polkadot utilizing the SS58 address format."
            )
        }.ToFrozenDictionary();

    public static BlockchainDefinition? GetDefinition(BlockchainType type)
        => Definitions.GetValueOrDefault(type);

    private static string DetectTonFormat(string address)
    {
        if (address.StartsWith("EQ", StringComparison.Ordinal))
            return "User-Friendly Bounceable (Base64url - 48 chars)";

        if (address.StartsWith("UQ", StringComparison.Ordinal))
            return "User-Friendly Non-Bounceable (Base64url - 48 chars)";

        if (address.Contains(':'))
            return "Raw Hex (workchain_id:account_id - 64 hex)";

        return "TON Standard Address";
    }

    private static string DetectBtcFormat(string address)
    {
        if (address.StartsWith("bc1q", StringComparison.OrdinalIgnoreCase))
            return "Native SegWit (Bech32 - P2WPKH / P2WSH)";

        if (address.StartsWith("bc1p", StringComparison.OrdinalIgnoreCase))
            return "Taproot (Bech32m - P2TR)";

        if (address.StartsWith('1'))
            return "Legacy (Base58 - P2PKH)";

        if (address.StartsWith('3'))
            return "Nested SegWit / Script Hash (Base58 - P2SH)";

        return "Bitcoin Standard Address";
    }
}
