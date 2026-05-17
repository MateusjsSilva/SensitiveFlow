namespace SensitiveFlow.Audit.EFCore.Replication;

/// <summary>
/// Configuration for multi-region audit trail replication.
/// </summary>
public class ReplicationOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether replication is enabled (default: false).
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Gets or sets the replication strategy: Synchronous, Asynchronous, EventualConsistency (default: EventualConsistency).
    /// </summary>
    public ReplicationStrategy Strategy { get; set; } = ReplicationStrategy.EventualConsistency;

    /// <summary>
    /// Gets or sets the list of replica connection strings (region1, region2, region3, etc).
    /// </summary>
    public List<string> ReplicaConnectionStrings { get; set; } = new();

    /// <summary>
    /// Gets or sets the replication batch size (default: 100 records).
    /// </summary>
    public int BatchSize { get; set; } = 100;

    /// <summary>
    /// Gets or sets the maximum time to wait for replication to complete (for synchronous mode, default: 5 seconds).
    /// </summary>
    public TimeSpan ReplicationTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Gets or sets the interval for retry attempts on failed replications (default: 1 minute).
    /// </summary>
    public TimeSpan RetryInterval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Gets or sets the maximum number of retry attempts (default: 5).
    /// </summary>
    public int MaxRetries { get; set; } = 5;

    /// <summary>
    /// Gets or sets a value indicating whether to verify data consistency after replication (default: true).
    /// </summary>
    public bool VerifyConsistency { get; set; } = true;

    /// <summary>
    /// Validates the options.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        if (ReplicaConnectionStrings.Count == 0)
        {
            throw new ArgumentException("At least one replica connection string must be configured.", nameof(ReplicaConnectionStrings));
        }

        foreach (var connectionString in ReplicaConnectionStrings)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentException("Connection strings must not be empty.", nameof(ReplicaConnectionStrings));
            }
        }

        if (BatchSize <= 0)
        {
            throw new ArgumentException("BatchSize must be greater than zero.", nameof(BatchSize));
        }

        if (ReplicationTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentException("ReplicationTimeout must be greater than zero.", nameof(ReplicationTimeout));
        }

        if (RetryInterval <= TimeSpan.Zero)
        {
            throw new ArgumentException("RetryInterval must be greater than zero.", nameof(RetryInterval));
        }

        if (MaxRetries < 0)
        {
            throw new ArgumentException("MaxRetries must be non-negative.", nameof(MaxRetries));
        }
    }
}

/// <summary>
/// Replication strategy options.
/// </summary>
public enum ReplicationStrategy
{
    /// <summary>
    /// Synchronous: Wait for all replicas to confirm before returning.
    /// </summary>
    Synchronous = 0,

    /// <summary>
    /// Asynchronous: Return immediately, replicate in background.
    /// </summary>
    Asynchronous = 1,

    /// <summary>
    /// Eventual Consistency: Replicate asynchronously with periodic consistency checks.
    /// </summary>
    EventualConsistency = 2
}
