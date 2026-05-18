namespace SensitiveFlow.Audit.EFCore.Compression;

/// <summary>
/// Configuration for audit record compression.
/// </summary>
public class CompressionOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether compression is enabled (default: true).
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the compression algorithm: None, GZip, Deflate, Brotli (default: GZip).
    /// </summary>
    public string Algorithm { get; set; } = "GZip";

    /// <summary>
    /// Gets or sets the age threshold in days before compressing records (default: 30 days).
    /// </summary>
    public int CompressAfterDays { get; set; } = 30;

    /// <summary>
    /// Gets or sets the batch size for compression operations (default: 10000 records).
    /// </summary>
    public int BatchSize { get; set; } = 10000;

    /// <summary>
    /// Gets or sets the maximum size of uncompressed data in megabytes before forcing compression (default: 100 MB).
    /// </summary>
    public int MaxUncompressedMb { get; set; } = 100;

    /// <summary>
    /// Validates the options.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        var validAlgorithms = new[] { "None", "GZip", "Deflate", "Brotli" };
        if (!validAlgorithms.Contains(Algorithm, StringComparer.Ordinal))
        {
            throw new ArgumentException($"Algorithm must be one of: {string.Join(", ", validAlgorithms)}", nameof(Algorithm));
        }

        if (CompressAfterDays < 0)
        {
            throw new ArgumentException("CompressAfterDays must be non-negative.", nameof(CompressAfterDays));
        }

        if (BatchSize <= 0)
        {
            throw new ArgumentException("BatchSize must be greater than zero.", nameof(BatchSize));
        }

        if (MaxUncompressedMb <= 0)
        {
            throw new ArgumentException("MaxUncompressedMb must be greater than zero.", nameof(MaxUncompressedMb));
        }
    }
}
