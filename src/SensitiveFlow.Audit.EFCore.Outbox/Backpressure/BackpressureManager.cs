namespace SensitiveFlow.Audit.EFCore.Outbox.Backpressure;

/// <summary>
/// Manages backpressure state and decision-making for outbox processing.
/// </summary>
public class BackpressureManager
{
    private readonly BackpressurePolicy _policy;
    private volatile bool _isPaused;
    private int _currentQueueSize;

    /// <summary>
    /// Gets whether processing is currently paused due to backpressure.
    /// </summary>
    public bool IsPaused => _isPaused;

    /// <summary>
    /// Gets the current queue size being tracked.
    /// </summary>
    public int CurrentQueueSize => _currentQueueSize;

    /// <summary>
    /// Initializes a new BackpressureManager with the specified policy.
    /// </summary>
    public BackpressureManager(BackpressurePolicy policy)
    {
        if (policy == null)
        {
            throw new ArgumentNullException(nameof(policy));
        }
        policy.Validate();
        _policy = policy;
        _isPaused = false;
        _currentQueueSize = 0;
    }

    /// <summary>
    /// Updates queue size and checks if backpressure should be applied.
    /// </summary>
    public void UpdateQueueSize(int newSize)
    {
        _currentQueueSize = newSize;

        if (!_policy.EnableAdaptiveBackpressure)
        {
            return;
        }

        if (newSize >= _policy.HighWaterMark && !_isPaused)
        {
            _isPaused = true;
        }
        else if (newSize <= _policy.LowWaterMark && _isPaused)
        {
            _isPaused = false;
        }
    }

    /// <summary>
    /// Gets delay to apply before next batch.
    /// </summary>
    public TimeSpan GetNextDelay()
    {
        return _isPaused ? _policy.BackoffDelay : _policy.DelayBetweenBatches;
    }

    /// <summary>
    /// Gets maximum number of records for next batch considering concurrency limits.
    /// </summary>
    public int GetMaxBatchSize()
    {
        return _policy.MaxBatchSize / Math.Max(1, _policy.MaxConcurrency);
    }

    /// <summary>
    /// Resets backpressure state.
    /// </summary>
    public void Reset()
    {
        _isPaused = false;
        _currentQueueSize = 0;
    }
}
