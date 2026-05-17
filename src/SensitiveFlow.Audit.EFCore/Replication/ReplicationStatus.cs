namespace SensitiveFlow.Audit.EFCore.Replication;

/// <summary>
/// Status of a replication operation to a specific replica.
/// </summary>
public class ReplicationStatus
{
    /// <summary>
    /// Gets or sets the replica connection string identifier.
    /// </summary>
    public required string ReplicaId { get; set; }

    /// <summary>
    /// Gets or sets whether the replication succeeded.
    /// </summary>
    public bool IsSuccessful { get; set; }

    /// <summary>
    /// Gets or sets the number of records replicated.
    /// </summary>
    public int RecordsReplicated { get; set; }

    /// <summary>
    /// Gets or sets the replication duration.
    /// </summary>
    public TimeSpan Duration { get; set; }

    /// <summary>
    /// Gets or sets when the replication was attempted.
    /// </summary>
    public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets the error message if replication failed.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Gets or sets the last known consistent timestamp on the replica.
    /// </summary>
    public DateTime? LastConsistentAt { get; set; }

    /// <summary>
    /// Gets or sets the number of retry attempts for this replication.
    /// </summary>
    public int RetryCount { get; set; }
}
