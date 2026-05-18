namespace SensitiveFlow.EFCore.Compression;

/// <summary>
/// Represents multiple audit records compressed/aggregated into a single entry.
/// </summary>
public class CompressedAuditRecord
{
    /// <summary>
    /// Unique identifier for this compressed record.
    /// </summary>
    public string RecordId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Data subject ID these changes relate to.
    /// </summary>
    public string DataSubjectId { get; set; } = null!;

    /// <summary>
    /// Entity type being audited.
    /// </summary>
    public string EntityType { get; set; } = null!;

    /// <summary>
    /// Number of individual changes compressed into this record.
    /// </summary>
    public int ChangeCount { get; set; }

    /// <summary>
    /// Number of distinct operations (Add/Modify/Delete).
    /// </summary>
    public int OperationCount => Operations.Distinct().Count();

    /// <summary>
    /// List of operation types included (Add, Modify, Delete).
    /// </summary>
    public HashSet<string> Operations { get; set; } = new();

    /// <summary>
    /// List of field names that were modified.
    /// </summary>
    public HashSet<string> ModifiedFields { get; set; } = new();

    /// <summary>
    /// Start time of the compression window.
    /// </summary>
    public DateTime WindowStartAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// End time of the compression window.
    /// </summary>
    public DateTime WindowEndAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Session ID if applicable (groups changes from same session).
    /// </summary>
    public string? SessionId { get; set; }

    /// <summary>
    /// Correlation ID for tracking related operations.
    /// </summary>
    public string? CorrelationId { get; set; }

    /// <summary>
    /// Actor ID who made the changes.
    /// </summary>
    public string? ActorId { get; set; }

    /// <summary>
    /// Summary summary (e.g. "5 changes to Customer: 3 Modify, 2 Add").
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// Details as JSON (if storing compressed data).
    /// </summary>
    public string? CompressedData { get; set; }

    /// <summary>
    /// Compression ratio (100% = no compression).
    /// </summary>
    public decimal CompressionRatio { get; set; }

    /// <summary>
    /// Gets window duration.
    /// </summary>
    public TimeSpan WindowDuration => WindowEndAt - WindowStartAt;

    /// <summary>
    /// Gets average operation frequency per second.
    /// </summary>
    public decimal OperationsPerSecond =>
        WindowDuration.TotalSeconds > 0
            ? ChangeCount / (decimal)WindowDuration.TotalSeconds
            : 0;

    /// <summary>
    /// Builds a human-readable summary of this compressed record.
    /// </summary>
    public string BuildSummary()
    {
        var opCounts = new Dictionary<string, int>();
        foreach (var op in Operations)
        {
            if (opCounts.ContainsKey(op))
            {
                opCounts[op]++;
            }
            else
            {
                opCounts[op] = 1;
            }
        }

        var opList = string.Join(", ", opCounts.Select(kv => $"{kv.Value} {kv.Key}"));
        return $"{ChangeCount} changes to {EntityType}: {opList}";
    }
}
