namespace SensitiveFlow.Anonymization.AuditTrailExport;

/// <summary>
/// Represents a single audit trail record for export.
/// </summary>
public class AuditRecord
{
    /// <summary>
    /// Gets or sets the entity type name.
    /// </summary>
    public string? EntityType { get; set; }

    /// <summary>
    /// Gets or sets the field or property name.
    /// </summary>
    public string? FieldName { get; set; }

    /// <summary>
    /// Gets or sets the operation type (Create, Read, Update, Delete, Export, etc).
    /// </summary>
    public string? Operation { get; set; }

    /// <summary>
    /// Gets or sets the timestamp of the operation.
    /// </summary>
    public DateTime? Timestamp { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the actor who performed the operation.
    /// </summary>
    public string? ActorId { get; set; }

    /// <summary>
    /// Gets or sets the IP address of the actor (may be masked).
    /// </summary>
    public string? IpAddress { get; set; }

    /// <summary>
    /// Gets or sets the reason or description of the operation.
    /// </summary>
    public string? Reason { get; set; }

    /// <summary>
    /// Gets or sets the old value before the operation (for updates).
    /// </summary>
    public string? OldValue { get; set; }

    /// <summary>
    /// Gets or sets the new value after the operation (for updates/creates).
    /// </summary>
    public string? NewValue { get; set; }
}
