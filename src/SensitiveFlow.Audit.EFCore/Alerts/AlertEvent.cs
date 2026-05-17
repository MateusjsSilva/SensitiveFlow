namespace SensitiveFlow.Audit.EFCore.Alerts;

/// <summary>
/// Represents a triggered alert event.
/// </summary>
public class AlertEvent
{
    /// <summary>
    /// Gets or sets the alert event ID.
    /// </summary>
    public string AlertId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Gets or sets the policy ID that triggered the alert.
    /// </summary>
    public required string PolicyId { get; set; }

    /// <summary>
    /// Gets or sets the alert name.
    /// </summary>
    public required string AlertName { get; set; }

    /// <summary>
    /// Gets or sets the timestamp when the alert was triggered.
    /// </summary>
    public DateTime TriggeredAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets the affected data subject ID(s).
    /// </summary>
    public List<string> AffectedSubjects { get; set; } = new();

    /// <summary>
    /// Gets or sets the alert message.
    /// </summary>
    public required string Message { get; set; }

    /// <summary>
    /// Gets or sets the actual value that triggered the alert.
    /// </summary>
    public int ActualValue { get; set; }

    /// <summary>
    /// Gets or sets the threshold value.
    /// </summary>
    public int ThresholdValue { get; set; }

    /// <summary>
    /// Gets or sets the alert severity.
    /// </summary>
    public AlertSeverity Severity { get; set; }

    /// <summary>
    /// Gets or sets the notification channels that received this alert.
    /// </summary>
    public List<string> NotifiedChannels { get; set; } = new();

    /// <summary>
    /// Gets or sets whether the alert has been acknowledged.
    /// </summary>
    public bool IsAcknowledged { get; set; }

    /// <summary>
    /// Gets or sets when the alert was acknowledged.
    /// </summary>
    public DateTime? AcknowledgedAt { get; set; }

    /// <summary>
    /// Gets or sets who acknowledged the alert.
    /// </summary>
    public string? AcknowledgedBy { get; set; }
}
