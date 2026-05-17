namespace SensitiveFlow.Audit.EFCore.Outbox.DeadLetterQueue;

/// <summary>
/// Configures dead letter queue handling for permanently failed outbox records.
/// </summary>
public class DeadLetterQueueOptions
{
    /// <summary>
    /// Maximum number of publication attempts before moving to DLQ.
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Target topic for dead lettered records.
    /// </summary>
    public string DeadLetterTopic { get; set; } = "audit-events-dlq";

    /// <summary>
    /// Whether to include original exception details in DLQ metadata.
    /// </summary>
    public bool IncludeExceptionDetails { get; set; } = true;

    /// <summary>
    /// Time span after which a failed record can be retried again (exponential backoff multiplier).
    /// </summary>
    public TimeSpan RetryDelayMultiplier { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Validates configuration consistency.
    /// </summary>
    public void Validate()
    {
        if (MaxRetries < 1)
        {
            throw new InvalidOperationException("MaxRetries must be at least 1.");
        }
        if (string.IsNullOrWhiteSpace(DeadLetterTopic))
        {
            throw new InvalidOperationException("DeadLetterTopic cannot be null or empty.");
        }
        if (RetryDelayMultiplier <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("RetryDelayMultiplier must be greater than zero.");
        }
    }
}
