namespace SensitiveFlow.Anonymization.AuditTrailExport;

/// <summary>
/// Configuration for audit trail export behavior.
/// </summary>
public class AuditTrailExportOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether to include audit trail details in data subject exports (default: true).
    /// </summary>
    public bool IncludeAuditDetailsInDataExport { get; set; } = true;

    /// <summary>
    /// Gets or sets the number of days of audit trail history to retain post-export (default: 2555 = 7 years).
    /// </summary>
    public int RetainAuditTrailDays { get; set; } = 2555;

    /// <summary>
    /// Gets or sets a value indicating whether to include actor IP addresses (default: true, may be masked).
    /// </summary>
    public bool IncludeActorIpAddress { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to include field value changes (default: true, may be redacted).
    /// </summary>
    public bool IncludeValueChanges { get; set; } = true;

    /// <summary>
    /// Validates the options.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        if (RetainAuditTrailDays < 0)
        {
            throw new ArgumentException("RetainAuditTrailDays must be non-negative.", nameof(RetainAuditTrailDays));
        }
    }
}
