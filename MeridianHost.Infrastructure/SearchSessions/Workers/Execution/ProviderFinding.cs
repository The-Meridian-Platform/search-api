using MeridianHost.Application.SearchSessions.Execute.Providers.Contracts;

namespace MeridianHost.Infrastructure.SearchSessions.Workers.Execution;

public sealed record ProviderFinding(string ProviderKey, RawSearchFinding Finding);
