namespace SensitiveFlow.Anonymization.IncrementalExport;

/// <summary>
/// Configuration for incremental export behavior.
/// </summary>
public class IncrementalExportOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether incremental exports are enabled (default: true).
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum age of a snapshot before triggering a full export (default: 30 days).
    /// </summary>
    public TimeSpan SnapshotExpiration { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// Gets or sets a value indicating whether to include deleted records in incremental exports (default: true).
    /// </summary>
    public bool IncludeDeletedRecords { get; set; } = true;

    /// <summary>
    /// Validates the options.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        if (SnapshotExpiration <= TimeSpan.Zero)
        {
            throw new ArgumentException("SnapshotExpiration must be greater than zero.", nameof(SnapshotExpiration));
        }
    }
}
