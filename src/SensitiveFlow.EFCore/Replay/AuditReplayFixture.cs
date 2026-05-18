namespace SensitiveFlow.EFCore.Replay;

/// <summary>
/// Captures audit state for replay testing and scenario reproduction.
/// </summary>
public class AuditReplayFixture
{
    /// <summary>
    /// Unique identifier for this fixture.
    /// </summary>
    public string FixtureId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Descriptive name for this test scenario.
    /// </summary>
    public string ScenarioName { get; set; } = null!;

    /// <summary>
    /// All audit records captured during the scenario.
    /// </summary>
    public List<AuditSnapshot> AuditSnapshots { get; set; } = new();

    /// <summary>
    /// Entity state snapshots (before/after).
    /// </summary>
    public List<EntitySnapshot> EntitySnapshots { get; set; } = new();

    /// <summary>
    /// Timestamp when fixture was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Version of SensitiveFlow used when capturing.
    /// </summary>
    public string? SensitiveFlowVersion { get; set; }

    /// <summary>
    /// Database system (SqlServer, PostgreSQL, etc).
    /// </summary>
    public string? DatabaseSystem { get; set; }

    /// <summary>
    /// Custom metadata for this fixture.
    /// </summary>
    public Dictionary<string, object?> Metadata { get; set; } = new();

    /// <summary>
    /// Number of audit records in this fixture.
    /// </summary>
    public int AuditRecordCount => AuditSnapshots.Count;

    /// <summary>
    /// Number of entity snapshots in this fixture.
    /// </summary>
    public int EntitySnapshotCount => EntitySnapshots.Count;

    /// <summary>
    /// Gets distinct data subjects in this fixture.
    /// </summary>
    public IEnumerable<string> GetDataSubjects() =>
        AuditSnapshots
            .Where(s => !string.IsNullOrEmpty(s.DataSubjectId))
            .Select(s => s.DataSubjectId)
            .Distinct();

    /// <summary>
    /// Gets distinct entity types in this fixture.
    /// </summary>
    public IEnumerable<string> GetEntityTypes() =>
        AuditSnapshots
            .Where(s => !string.IsNullOrEmpty(s.EntityType))
            .Select(s => s.EntityType)
            .Distinct();
}

/// <summary>
/// Represents a captured audit record snapshot.
/// </summary>
public class AuditSnapshot
{
    /// <summary>
    /// The audit record content as JSON.
    /// </summary>
    public string RecordJson { get; set; } = null!;

    /// <summary>
    /// Data subject ID this audit relates to.
    /// </summary>
    public string DataSubjectId { get; set; } = null!;

    /// <summary>
    /// Entity type being audited.
    /// </summary>
    public string EntityType { get; set; } = null!;

    /// <summary>
    /// Operation performed (Add, Modify, Delete).
    /// </summary>
    public string Operation { get; set; } = null!;

    /// <summary>
    /// Field name that was modified.
    /// </summary>
    public string FieldName { get; set; } = null!;

    /// <summary>
    /// Timestamp when this audit was recorded.
    /// </summary>
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Actor ID from the audit context.
    /// </summary>
    public string? ActorId { get; set; }
}

/// <summary>
/// Represents a captured entity state snapshot.
/// </summary>
public class EntitySnapshot
{
    /// <summary>
    /// Entity type.
    /// </summary>
    public string EntityType { get; set; } = null!;

    /// <summary>
    /// Entity ID.
    /// </summary>
    public string EntityId { get; set; } = null!;

    /// <summary>
    /// State (Added, Unchanged, Modified, Deleted).
    /// </summary>
    public string State { get; set; } = null!;

    /// <summary>
    /// Current values as JSON.
    /// </summary>
    public string CurrentValuesJson { get; set; } = null!;

    /// <summary>
    /// Original values as JSON (if modified/deleted).
    /// </summary>
    public string? OriginalValuesJson { get; set; }

    /// <summary>
    /// Timestamp when snapshot was taken.
    /// </summary>
    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;
}
