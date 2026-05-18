namespace SensitiveFlow.Tool.DiffReporting;

/// <summary>
/// Represents a diff report comparing two analysis snapshots.
/// </summary>
public class DiffReport
{
    /// <summary>
    /// Unique identifier for this report.
    /// </summary>
    public string ReportId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Baseline/before snapshot timestamp.
    /// </summary>
    public DateTime BaselineTimestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Current/after snapshot timestamp.
    /// </summary>
    public DateTime CurrentTimestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Time span between snapshots.
    /// </summary>
    public TimeSpan ElapsedTime => CurrentTimestamp - BaselineTimestamp;

    /// <summary>
    /// New entities added since baseline.
    /// </summary>
    public List<string> AddedEntities { get; set; } = new();

    /// <summary>
    /// Entities removed since baseline.
    /// </summary>
    public List<string> RemovedEntities { get; set; } = new();

    /// <summary>
    /// New sensitive fields added.
    /// </summary>
    public List<FieldChange> AddedFields { get; set; } = new();

    /// <summary>
    /// Sensitive fields removed.
    /// </summary>
    public List<FieldChange> RemovedFields { get; set; } = new();

    /// <summary>
    /// Fields with changed redaction rules.
    /// </summary>
    public List<RedactionRuleChange> ChangedRedactionRules { get; set; } = new();

    /// <summary>
    /// New validation rules added.
    /// </summary>
    public List<string> NewValidationRules { get; set; } = new();

    /// <summary>
    /// Configuration changes made.
    /// </summary>
    public List<ConfigurationChange> ConfigurationChanges { get; set; } = new();

    /// <summary>
    /// Issues fixed since baseline.
    /// </summary>
    public List<string> FixedIssues { get; set; } = new();

    /// <summary>
    /// New issues introduced.
    /// </summary>
    public List<string> NewIssues { get; set; } = new();

    /// <summary>
    /// Impact assessment summary.
    /// </summary>
    public string? ImpactSummary { get; set; }

    /// <summary>
    /// Gets the total number of changes.
    /// </summary>
    public int TotalChanges =>
        AddedEntities.Count +
        RemovedEntities.Count +
        AddedFields.Count +
        RemovedFields.Count +
        ChangedRedactionRules.Count +
        ConfigurationChanges.Count;

    /// <summary>
    /// Gets whether any breaking changes were introduced.
    /// </summary>
    public bool HasBreakingChanges =>
        RemovedEntities.Count > 0 ||
        RemovedFields.Count > 0 ||
        ChangedRedactionRules.Any(r => r.IsBreakingChange);

    /// <summary>
    /// Gets change risk level (Low, Medium, High, Critical).
    /// </summary>
    public string GetRiskLevel()
    {
        if (NewIssues.Count > 5 || HasBreakingChanges)
        {
            return "Critical";
        }
        if (NewIssues.Count > 0 || ChangedRedactionRules.Count > 3)
        {
            return "High";
        }
        if (AddedFields.Count > 5 || ConfigurationChanges.Count > 2)
        {
            return "Medium";
        }
        return "Low";
    }
}

/// <summary>
/// Represents a change to a field (added or removed).
/// </summary>
public class FieldChange
{
    /// <summary>
    /// Entity containing the field.
    /// </summary>
    public string EntityName { get; set; } = null!;

    /// <summary>
    /// Field name that changed.
    /// </summary>
    public string FieldName { get; set; } = null!;

    /// <summary>
    /// Field type.
    /// </summary>
    public string FieldType { get; set; } = null!;

    /// <summary>
    /// Whether this field has PersonalData attribute.
    /// </summary>
    public bool IsPersonalData { get; set; }

    /// <summary>
    /// Whether this field has SensitiveData attribute.
    /// </summary>
    public bool IsSensitiveData { get; set; }

    /// <summary>
    /// Current redaction mode (if applicable).
    /// </summary>
    public string? RedactionMode { get; set; }

    /// <summary>
    /// When the change occurred.
    /// </summary>
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Represents a change to redaction rules.
/// </summary>
public class RedactionRuleChange
{
    /// <summary>
    /// Field affected.
    /// </summary>
    public string FieldIdentifier { get; set; } = null!;

    /// <summary>
    /// Previous redaction mode.
    /// </summary>
    public string OldMode { get; set; } = null!;

    /// <summary>
    /// New redaction mode.
    /// </summary>
    public string NewMode { get; set; } = null!;

    /// <summary>
    /// Whether this change breaks existing contracts.
    /// </summary>
    public bool IsBreakingChange { get; set; }

    /// <summary>
    /// Explanation of why the rule changed.
    /// </summary>
    public string? Reason { get; set; }

    /// <summary>
    /// When the change was made.
    /// </summary>
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Represents a configuration change.
/// </summary>
public class ConfigurationChange
{
    /// <summary>
    /// Configuration key that changed.
    /// </summary>
    public string ConfigKey { get; set; } = null!;

    /// <summary>
    /// Previous configuration value.
    /// </summary>
    public string? OldValue { get; set; }

    /// <summary>
    /// New configuration value.
    /// </summary>
    public string? NewValue { get; set; }

    /// <summary>
    /// Impact of this change.
    /// </summary>
    public string Impact { get; set; } = "Unknown";

    /// <summary>
    /// When the change was made.
    /// </summary>
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}
