namespace SensitiveFlow.Anonymization.AuditTrailExport;

/// <summary>
/// Audit trail export data with statistics and metadata.
/// </summary>
public class AuditTrailExportData
{
    /// <summary>
    /// Gets or sets the data subject ID.
    /// </summary>
    public required string DataSubjectId { get; set; }

    /// <summary>
    /// Gets or sets the audit records.
    /// </summary>
    public List<AuditRecord> Records { get; set; } = new();

    /// <summary>
    /// Gets or sets the total number of audit records.
    /// </summary>
    public int TotalRecords { get; set; }

    /// <summary>
    /// Gets or sets the count of each operation type.
    /// </summary>
    public Dictionary<string, int> OperationCounts { get; set; } = new();

    /// <summary>
    /// Gets or sets the number of unique actors who accessed/modified data.
    /// </summary>
    public int UniqueActors { get; set; }

    /// <summary>
    /// Gets or sets the timestamp of the earliest audit record.
    /// </summary>
    public DateTime? EarliestTimestamp { get; set; }

    /// <summary>
    /// Gets or sets the timestamp of the latest audit record.
    /// </summary>
    public DateTime? LatestTimestamp { get; set; }

    /// <summary>
    /// Gets or sets when the audit trail was exported.
    /// </summary>
    public DateTime ExportedAt { get; set; }

    /// <summary>
    /// Gets or sets whether to include audit details in the data export alongside PII.
    /// </summary>
    public bool IncludeAuditDetailsInDataExport { get; set; }

    /// <summary>
    /// Gets or sets the number of days to retain the audit trail (for retention policy).
    /// </summary>
    public int RetainAuditTrailDays { get; set; }
}
