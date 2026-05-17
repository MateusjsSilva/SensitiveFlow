namespace SensitiveFlow.Audit.Snapshots.EFCore.DeltaCompression;

/// <summary>
/// Configures delta compression for snapshot storage optimization.
/// </summary>
public class DeltaCompressionOptions
{
    /// <summary>
    /// Whether to enable delta compression (only store changed fields).
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Minimum size in bytes to apply compression (smaller snapshots stored as-is).
    /// </summary>
    public int MinimumSizeBytes { get; set; } = 256;

    /// <summary>
    /// Whether to include unchanged field names in delta for clarity.
    /// </summary>
    public bool IncludeUnchangedFieldNames { get; set; } = false;

    /// <summary>
    /// Compression algorithm to use.
    /// </summary>
    public CompressionAlgorithm Algorithm { get; set; } = CompressionAlgorithm.GZip;

    /// <summary>
    /// Validates configuration consistency.
    /// </summary>
    public void Validate()
    {
        if (MinimumSizeBytes < 0)
        {
            throw new InvalidOperationException("MinimumSizeBytes cannot be negative.");
        }
    }
}

/// <summary>
/// Supported compression algorithms for deltas.
/// </summary>
public enum CompressionAlgorithm
{
    /// <summary>
    /// No compression, store deltas as-is.
    /// </summary>
    None = 0,

    /// <summary>
    /// GZip compression (default, good compression ratio).
    /// </summary>
    GZip = 1,

    /// <summary>
    /// Deflate compression (lightweight).
    /// </summary>
    Deflate = 2,

    /// <summary>
    /// Brotli compression (highest ratio, slower).
    /// </summary>
    Brotli = 3
}
