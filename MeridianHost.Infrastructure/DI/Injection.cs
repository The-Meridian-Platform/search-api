using System.Globalization;
using MeridianHost.Application.SearchSessions.Execute.Broadcasting.Repositories;
using MeridianHost.Application.SearchSessions.Execute.Providers;
using MeridianHost.Application.SearchSessions.Execute.Queue;
using MeridianHost.Infrastructure.SearchSessions.Broadcasting;
using MeridianHost.Infrastructure.SearchSessions.Queue;
using MeridianHost.Infrastructure.SearchSessions.Workers;
using MeridianHost.Infrastructure.SearchSessions.Workers.Execution;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MeridianHost.Infrastructure.DI;

public static class Injection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<ISearchWorkQueue, SearchWorkQueue>();
        services.AddSingleton(BuildBroadcastOptions(configuration));
        services.AddSingleton<ISearchSessionBroadcaster, SearchSessionBroadcaster>();
        services.AddSingleton(BuildExecutionOptions(configuration));
        services.AddTransient<SearchProviderFanOut>();
        services.AddTransient<SearchSessionFinalizer>();
        services.AddTransient<SearchSessionProcessor>();

        services.AddHttpClient();

        // Auto registration of services in DI
        var providerTypes = typeof(Injection).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } 
                        && typeof(ISearchProvider).IsAssignableFrom(t));

        foreach (var type in providerTypes)
        {
            services.AddTransient(type, sp =>
            {
                var factory = sp.GetRequiredService<IHttpClientFactory>();
                var httpClient = factory.CreateClient(type.Name);
                return ActivatorUtilities.CreateInstance(sp, type, httpClient);
            });

            services.AddTransient(typeof(ISearchProvider), sp => sp.GetRequiredService(type));
        }

        services.AddHostedService<SearchExecutionWorker>();

        services.AddGrpc();
        
        return services;
    }

    private static BroadcastOptions BuildBroadcastOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection("Broadcasting");
        var options = new BroadcastOptions();

        if (int.TryParse(section["SubscriberBufferSize"], out var bufferSize) && bufferSize > 0)
            options = options with { SubscriberBufferSize = bufferSize };

        return options;
    }

    private static SearchExecutionOptions BuildExecutionOptions(IConfiguration configuration)
    {
        var section = configuration.GetSection("SearchExecution");
        var options = new SearchExecutionOptions();

        if (int.TryParse(section["MaxDegreeOfParallelism"], out var maxDegree) && maxDegree > 0)
            options = options with { MaxDegreeOfParallelism = maxDegree };

        if (int.TryParse(section["FindingsBatchSize"], out var batchSize) && batchSize > 0)
            options = options with { FindingsBatchSize = batchSize };

        if (TimeSpan.TryParse(section["SessionTimeout"], CultureInfo.InvariantCulture, out var timeout) &&
            timeout > TimeSpan.Zero)
        {
            options = options with { SessionTimeout = timeout };
        }

        return options;
    }
}
