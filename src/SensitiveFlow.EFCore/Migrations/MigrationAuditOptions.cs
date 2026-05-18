namespace SensitiveFlow.EFCore.Migrations;

/// <summary>
/// Configures EF Core migration auditing options.
/// </summary>
public class MigrationAuditOptions
{
    /// <summary>
    /// Whether to log migration executions to audit store.
    /// </summary>
    public bool LogMigrations { get; set; } = true;

    /// <summary>
    /// Whether to capture schema changes (added/removed columns).
    /// </summary>
    public bool CaptureSchemaChanges { get; set; } = true;

    /// <summary>
    /// Whether to track data migration operations (data transformation steps).
    /// </summary>
    public bool TrackDataOperations { get; set; } = false;

    /// <summary>
    /// Validate migration names against a pattern (e.g. timestamp or semantic versioning).
    /// </summary>
    public string? MigrationNamePattern { get; set; }

    /// <summary>
    /// Validates configuration consistency.
    /// </summary>
    public void Validate()
    {
        if (!string.IsNullOrWhiteSpace(MigrationNamePattern))
        {
            try
            {
                _ = new System.Text.RegularExpressions.Regex(MigrationNamePattern);
            }
            catch (System.Text.RegularExpressions.RegexParseException ex)
            {
                throw new InvalidOperationException(
                    $"MigrationNamePattern is not a valid regex: {ex.Message}");
            }
        }
    }
}
