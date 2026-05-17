namespace SensitiveFlow.Audit.EFCore.Compression;

/// <summary>
/// Represents a compressed batch of audit records with metadata.
/// </summary>
public class CompressedAuditBatch
{
    /// <summary>
    /// Gets or sets the original size in bytes before compression.
    /// </summary>
    public long OriginalSizeBytes { get; set; }

    /// <summary>
    /// Gets or sets the size in bytes after compression.
    /// </summary>
    public long CompressedSizeBytes { get; set; }

    /// <summary>
    /// Gets or sets the compression ratio as a percentage (0-100).
    /// </summary>
    public double CompressionRatio { get; set; }

    /// <summary>
    /// Gets or sets the compression algorithm used.
    /// </summary>
    public string? Algorithm { get; set; }

    /// <summary>
    /// Gets or sets the compressed data in Base64 encoding.
    /// </summary>
    public string? CompressedData { get; set; }

    /// <summary>
    /// Gets or sets when the compression was performed.
    /// </summary>
    public DateTime CompressedAt { get; set; }

    /// <summary>
    /// Calculates the space saved by compression.
    /// </summary>
    /// <returns>Number of bytes saved.</returns>
    public long GetBytesSaved()
    {
        return OriginalSizeBytes - CompressedSizeBytes;
    }

    /// <summary>
    /// Calculates the compression ratio as a decimal (0-1).
    /// </summary>
    /// <returns>Compression ratio (e.g., 0.35 = 35% compression).</returns>
    public double GetCompressionRatioDecimal()
    {
        return CompressionRatio / 100.0;
    }
}
