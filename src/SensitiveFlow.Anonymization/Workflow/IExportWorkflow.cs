namespace SensitiveFlow.Anonymization.Workflow;

/// <summary>
/// Defines the workflow for automated data subject export delivery and archival.
/// </summary>
public interface IExportWorkflow
{
    /// <summary>
    /// Executes the export workflow: queries data, formats export, and delivers via configured channels.
    /// </summary>
    /// <param name="dataSubjectId">The subject identifier to export.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Result containing delivery status and artifacts.</returns>
    Task<ExportWorkflowResult> ExecuteAsync(string dataSubjectId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Result of an export workflow execution.
/// </summary>
public class ExportWorkflowResult
{
    /// <summary>
    /// Gets or sets the data subject ID.
    /// </summary>
    public required string DataSubjectId { get; set; }

    /// <summary>
    /// Gets or sets the timestamp when the export was generated.
    /// </summary>
    public DateTime ExportedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets the total number of records exported.
    /// </summary>
    public int TotalRecords { get; set; }

    /// <summary>
    /// Gets or sets the export file size in bytes.
    /// </summary>
    public long FileSizeBytes { get; set; }

    /// <summary>
    /// Gets or sets the list of delivery channels used (email, portal, etc).
    /// </summary>
    public List<string> DeliveryChannels { get; set; } = new();

    /// <summary>
    /// Gets or sets whether the export was successfully delivered.
    /// </summary>
    public bool IsDelivered { get; set; }

    /// <summary>
    /// Gets or sets optional error message if delivery failed.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Gets or sets the archive location (S3 URI, blob path, etc).
    /// </summary>
    public string? ArchiveLocation { get; set; }
}
