namespace SensitiveFlow.EFCore.Migrations;

/// <summary>
/// Represents an audit record for a database migration execution.
/// </summary>
public class MigrationAuditRecord
{
    /// <summary>
    /// Unique identifier for this migration audit record.
    /// </summary>
    public string RecordId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Name of the migration that was executed.
    /// </summary>
    public string MigrationName { get; set; } = null!;

    /// <summary>
    /// Unique identifier of the migration (typically hash or timestamp).
    /// </summary>
    public string MigrationId { get; set; } = null!;

    /// <summary>
    /// Whether this migration was applied (vs reverted).
    /// </summary>
    public bool IsApplied { get; set; } = true;

    /// <summary>
    /// Execution status (Success, Failed, Partial, RolledBack).
    /// </summary>
    public string Status { get; set; } = "Success";

    /// <summary>
    /// Execution duration in milliseconds.
    /// </summary>
    public long ExecutionDurationMs { get; set; }

    /// <summary>
    /// List of schema changes introduced (e.g. "Added column 'Email' to 'Users' table").
    /// </summary>
    public List<string> SchemaChanges { get; set; } = new();

    /// <summary>
    /// Actor ID who applied the migration.
    /// </summary>
    public string? AppliedBy { get; set; }

    /// <summary>
    /// Timestamp when migration was applied.
    /// </summary>
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Migration order number (helps ordering migrations).
    /// </summary>
    public int? SequenceNumber { get; set; }

    /// <summary>
    /// Error message if migration failed.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Data operation description if data migration occurred.
    /// </summary>
    public string? DataOperationDescription { get; set; }

    /// <summary>
    /// Number of rows affected by data operations.
    /// </summary>
    public int RowsAffected { get; set; }

    /// <summary>
    /// Count of schema changes.
    /// </summary>
    public int ChangeCount => SchemaChanges.Count;

    /// <summary>
    /// Indicates whether this migration is reversible.
    /// </summary>
    public bool IsReversible { get; set; } = true;
}
