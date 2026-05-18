namespace SensitiveFlow.Audit.EFCore.Outbox.DeadLetterQueue;

/// <summary>
/// Represents an entry in the dead letter queue.
/// </summary>
public class DeadLetterQueueEntry
{
    /// <summary>
    /// Original outbox record ID.
    /// </summary>
    public string OriginalOutboxId { get; set; } = null!;

    /// <summary>
    /// Number of times publication was attempted.
    /// </summary>
    public int AttemptCount { get; set; }

    /// <summary>
    /// Last exception message from publication attempt.
    /// </summary>
    public string? LastErrorMessage { get; set; }

    /// <summary>
    /// Stack trace from last failure (if IncludeExceptionDetails enabled).
    /// </summary>
    public string? LastErrorStackTrace { get; set; }

    /// <summary>
    /// Original audit record content/payload.
    /// </summary>
    public string RecordContent { get; set; } = null!;

    /// <summary>
    /// Timestamp when record was moved to DLQ.
    /// </summary>
    public DateTime MovedToDlqAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Timestamp of last publication attempt.
    /// </summary>
    public DateTime? LastAttemptAt { get; set; }

    /// <summary>
    /// Whether this DLQ entry has been processed/reviewed.
    /// </summary>
    public bool IsProcessed { get; set; }
}
