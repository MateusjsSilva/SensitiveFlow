namespace SensitiveFlow.EFCore.Compression;

/// <summary>
/// Configures record compression for high-volume audit scenarios.
/// </summary>
public class RecordCompressionOptions
{
    /// <summary>
    /// Whether to enable record compression/aggregation.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Time window for grouping changes (e.g. aggregate changes within 1 minute).
    /// </summary>
    public TimeSpan AggregationWindow { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Minimum number of changes to trigger compression.
    /// </summary>
    public int MinChangesPerGroup { get; set; } = 5;

    /// <summary>
    /// Maximum number of changes to aggregate into single record.
    /// </summary>
    public int MaxChangesPerRecord { get; set; } = 100;

    /// <summary>
    /// Whether to keep original granular records alongside compressed ones.
    /// </summary>
    public bool RetainOriginalRecords { get; set; } = false;

    /// <summary>
    /// Compression strategy (Count-based or Time-based).
    /// </summary>
    public CompressionStrategy Strategy { get; set; } = CompressionStrategy.TimeBased;

    /// <summary>
    /// Validates configuration consistency.
    /// </summary>
    public void Validate()
    {
        if (AggregationWindow <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("AggregationWindow must be greater than zero.");
        }
        if (MinChangesPerGroup < 1)
        {
            throw new InvalidOperationException("MinChangesPerGroup must be at least 1.");
        }
        if (MaxChangesPerRecord < MinChangesPerGroup)
        {
            throw new InvalidOperationException("MaxChangesPerRecord must be >= MinChangesPerGroup.");
        }
    }
}

/// <summary>
/// Strategy for when to compress records.
/// </summary>
public enum CompressionStrategy
{
    /// <summary>
    /// Compress based on time window elapsed.
    /// </summary>
    TimeBased = 0,

    /// <summary>
    /// Compress when minimum change count is reached.
    /// </summary>
    CountBased = 1,

    /// <summary>
    /// Compress based on memory usage of pending records.
    /// </summary>
    MemoryBased = 2
}
