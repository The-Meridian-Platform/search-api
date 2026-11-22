namespace MeridianHost.Infrastructure.SearchSessions.Providers.Blockchain.Detector.Contracts;

public sealed record BlockchainDefinition(
    string DisplayName,
    Func<string, string> FormatDetector,
    string ExplorerUrlTemplate,
    IReadOnlyList<string> SupportedChains,
    string Description);
