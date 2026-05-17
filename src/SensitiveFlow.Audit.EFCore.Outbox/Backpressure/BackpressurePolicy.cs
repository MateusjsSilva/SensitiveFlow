namespace SensitiveFlow.Audit.EFCore.Outbox.Backpressure;

/// <summary>
/// Configures backpressure handling to limit publication rate and prevent downstream overload.
/// </summary>
public class BackpressurePolicy
{
    /// <summary>
    /// Maximum number of records to process in a single batch.
    /// </summary>
    public int MaxBatchSize { get; set; } = 100;

    /// <summary>
    /// Delay between processing batches.
    /// </summary>
    public TimeSpan DelayBetweenBatches { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Maximum number of concurrent publication tasks.
    /// </summary>
    public int MaxConcurrency { get; set; } = 5;

    /// <summary>
    /// Time to wait before processing next batch if downstream is overloaded.
    /// </summary>
    public TimeSpan BackoffDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Whether to pause processing when certain thresholds are exceeded.
    /// </summary>
    public bool EnableAdaptiveBackpressure { get; set; } = true;

    /// <summary>
    /// Queue size threshold that triggers adaptive backpressure pause.
    /// </summary>
    public int HighWaterMark { get; set; } = 1000;

    /// <summary>
    /// Queue size threshold that resumes processing after pause.
    /// </summary>
    public int LowWaterMark { get; set; } = 500;

    /// <summary>
    /// Validates configuration consistency.
    /// </summary>
    public void Validate()
    {
        if (MaxBatchSize < 1)
        {
            throw new InvalidOperationException("MaxBatchSize must be at least 1.");
        }
        if (MaxConcurrency < 1)
        {
            throw new InvalidOperationException("MaxConcurrency must be at least 1.");
        }
        if (DelayBetweenBatches < TimeSpan.Zero)
        {
            throw new InvalidOperationException("DelayBetweenBatches cannot be negative.");
        }
        if (BackoffDelay < TimeSpan.Zero)
        {
            throw new InvalidOperationException("BackoffDelay cannot be negative.");
        }
        if (HighWaterMark <= LowWaterMark)
        {
            throw new InvalidOperationException("HighWaterMark must be greater than LowWaterMark.");
        }
    }
}
