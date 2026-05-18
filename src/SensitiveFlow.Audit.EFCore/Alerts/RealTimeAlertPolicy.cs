namespace SensitiveFlow.Audit.EFCore.Alerts;

/// <summary>
/// Defines real-time alert policies for suspicious audit patterns.
/// </summary>
public class RealTimeAlertPolicy
{
    /// <summary>
    /// Gets or sets the alert policy identifier.
    /// </summary>
    public string PolicyId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Gets or sets the alert name.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// Gets or sets the alert description.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets the pattern to detect: BulkDelete, MultipleIps, UnusualHour, FailedAccess, DataExport (default: BulkDelete).
    /// </summary>
    public AlertPatternType PatternType { get; set; } = AlertPatternType.BulkDelete;

    /// <summary>
    /// Gets or sets the threshold for triggering the alert (e.g., 10 delete operations in 1 minute).
    /// </summary>
    public int Threshold { get; set; } = 10;

    /// <summary>
    /// Gets or sets the time window for evaluating the pattern (default: 1 minute).
    /// </summary>
    public TimeSpan TimeWindow { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Gets or sets the alert severity: Info, Warning, Critical (default: Warning).
    /// </summary>
    public AlertSeverity Severity { get; set; } = AlertSeverity.Warning;

    /// <summary>
    /// Gets or sets a value indicating whether the alert is enabled (default: true).
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the notification channels: Email, Webhook, Kafka, SignalR (default: empty).
    /// </summary>
    public List<string> NotificationChannels { get; set; } = new();

    /// <summary>
    /// Validates the alert policy.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new ArgumentException("Name must not be empty.", nameof(Name));
        }

        if (Threshold <= 0)
        {
            throw new ArgumentException("Threshold must be greater than zero.", nameof(Threshold));
        }

        if (TimeWindow <= TimeSpan.Zero)
        {
            throw new ArgumentException("TimeWindow must be greater than zero.", nameof(TimeWindow));
        }
    }
}

/// <summary>
/// Alert pattern types for detection.
/// </summary>
public enum AlertPatternType
{
    /// <summary>
    /// Multiple records deleted in a short time.
    /// </summary>
    BulkDelete = 0,

    /// <summary>
    /// Same subject accessed from multiple IP addresses.
    /// </summary>
    MultipleIps = 1,

    /// <summary>
    /// Access outside normal business hours.
    /// </summary>
    UnusualHour = 2,

    /// <summary>
    /// Repeated failed access attempts.
    /// </summary>
    FailedAccess = 3,

    /// <summary>
    /// Large volume data export request.
    /// </summary>
    DataExport = 4
}

/// <summary>
/// Alert severity levels.
/// </summary>
public enum AlertSeverity
{
    /// <summary>
    /// Informational alert.
    /// </summary>
    Info = 0,

    /// <summary>
    /// Warning alert.
    /// </summary>
    Warning = 1,

    /// <summary>
    /// Critical alert requiring immediate attention.
    /// </summary>
    Critical = 2
}
