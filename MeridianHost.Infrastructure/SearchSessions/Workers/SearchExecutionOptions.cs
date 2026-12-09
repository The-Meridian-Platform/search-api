namespace MeridianHost.Infrastructure.SearchSessions.Workers;

public sealed record SearchExecutionOptions
{
    /// <summary>
    /// How many search sessions may be processed at the same time.
    /// </summary>
    public int MaxDegreeOfParallelism { get; init; } = Math.Max(1, Environment.ProcessorCount / 2);

    /// <summary>
    /// Findings are persisted to the database in batches of this size.
    /// </summary>
    public int FindingsBatchSize { get; init; } = 25;

    /// <summary>
    /// A hard limit for a single search session. Prevents one slow provider from blocking a slot forever.
    /// </summary>
    public TimeSpan SessionTimeout { get; init; } = TimeSpan.FromMinutes(5);
}
