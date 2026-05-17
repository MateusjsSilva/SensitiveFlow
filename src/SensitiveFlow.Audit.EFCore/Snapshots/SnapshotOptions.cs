namespace SensitiveFlow.Audit.EFCore.Snapshots;

/// <summary>
/// Configuration for immutable audit snapshots.
/// </summary>
public class SnapshotOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether snapshots are enabled (default: true).
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the frequency at which snapshots are created (default: 1000 records).
    /// </summary>
    public int SnapshotIntervalRecords { get; set; } = 1000;

    /// <summary>
    /// Gets or sets the time interval for creating snapshots (default: 24 hours).
    /// </summary>
    public TimeSpan SnapshotIntervalTime { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// Gets or sets a value indicating whether to compute content hashes (default: true).
    /// </summary>
    public bool ComputeContentHash { get; set; } = true;

    /// <summary>
    /// Gets or sets the compression algorithm for snapshot data: None, GZip, Deflate, Brotli (default: GZip).
    /// </summary>
    public string CompressionAlgorithm { get; set; } = "GZip";

    /// <summary>
    /// Gets or sets a value indicating whether to verify snapshots on read (default: true).
    /// </summary>
    public bool VerifyOnRead { get; set; } = true;

    /// <summary>
    /// Validates the options.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        if (SnapshotIntervalRecords <= 0)
        {
            throw new ArgumentException("SnapshotIntervalRecords must be greater than zero.", nameof(SnapshotIntervalRecords));
        }

        if (SnapshotIntervalTime <= TimeSpan.Zero)
        {
            throw new ArgumentException("SnapshotIntervalTime must be greater than zero.", nameof(SnapshotIntervalTime));
        }

        var validAlgorithms = new[] { "None", "GZip", "Deflate", "Brotli" };
        if (!validAlgorithms.Contains(CompressionAlgorithm, StringComparer.Ordinal))
        {
            throw new ArgumentException($"CompressionAlgorithm must be one of: {string.Join(", ", validAlgorithms)}", nameof(CompressionAlgorithm));
        }
    }
}
