namespace SensitiveFlow.Audit.Snapshots.EFCore.DeltaCompression;

/// <summary>
/// Represents a compressed delta between two snapshots.
/// </summary>
public class SnapshotDelta
{
    /// <summary>
    /// Original snapshot ID that this delta is based on.
    /// </summary>
    public string BaseSnapshotId { get; set; } = null!;

    /// <summary>
    /// Changed field names and their new values.
    /// </summary>
    public Dictionary<string, object?> ChangedFields { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Deleted field names (for tracking field removal).
    /// </summary>
    public HashSet<string> DeletedFields { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Compression algorithm used for this delta.
    /// </summary>
    public CompressionAlgorithm Algorithm { get; set; } = CompressionAlgorithm.GZip;

    /// <summary>
    /// Original size before compression (in bytes).
    /// </summary>
    public long OriginalSize { get; set; }

    /// <summary>
    /// Compressed size (in bytes), 0 if not compressed.
    /// </summary>
    public long CompressedSize { get; set; }

    /// <summary>
    /// Gets compression ratio as percentage (100% = no compression).
    /// </summary>
    public decimal CompressionRatio => CompressedSize > 0 ? (CompressedSize * 100m) / OriginalSize : 100m;

    /// <summary>
    /// Timestamp when delta was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Count of changed fields.
    /// </summary>
    public int ChangeCount => ChangedFields.Count + DeletedFields.Count;

    /// <summary>
    /// Indicates whether this delta is empty (no changes).
    /// </summary>
    public bool IsEmpty => ChangedFields.Count == 0 && DeletedFields.Count == 0;
}
