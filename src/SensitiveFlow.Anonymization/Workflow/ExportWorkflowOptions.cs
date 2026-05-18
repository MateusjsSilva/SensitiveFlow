namespace SensitiveFlow.Anonymization.Workflow;

/// <summary>
/// Configuration for automated export workflow.
/// </summary>
public class ExportWorkflowOptions
{
    /// <summary>
    /// Gets or sets the delivery channels (email, secure_portal, sftp, etc).
    /// </summary>
    public List<string> DeliveryChannels { get; set; } = new();

    /// <summary>
    /// Gets or sets the email template ID for automated delivery (optional).
    /// </summary>
    public string? EmailTemplateId { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to archive the export (default: true).
    /// </summary>
    public bool ArchiveExport { get; set; } = true;

    /// <summary>
    /// Gets or sets the archive retention period (default: 7 years for compliance).
    /// </summary>
    public TimeSpan ArchiveRetention { get; set; } = TimeSpan.FromDays(365 * 7);

    /// <summary>
    /// Gets or sets the maximum time to wait for delivery before timing out (default: 30 seconds).
    /// </summary>
    public TimeSpan DeliveryTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets or sets a value indicating whether to encrypt the export file (default: true).
    /// </summary>
    public bool EncryptExport { get; set; } = true;

    /// <summary>
    /// Validates the options.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        if (ArchiveRetention <= TimeSpan.Zero)
        {
            throw new ArgumentException("ArchiveRetention must be greater than zero.", nameof(ArchiveRetention));
        }

        if (DeliveryTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentException("DeliveryTimeout must be greater than zero.", nameof(DeliveryTimeout));
        }
    }
}
