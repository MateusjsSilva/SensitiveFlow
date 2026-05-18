namespace SensitiveFlow.EFCore.RawSql;

/// <summary>
/// Configures raw SQL audit handling options.
/// </summary>
public class RawSqlAuditOptions
{
    /// <summary>
    /// Whether to enable raw SQL command auditing.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Maximum length of SQL query to store in audit (prevents storing massive queries).
    /// </summary>
    public int MaxQueryLength { get; set; } = 4000;

    /// <summary>
    /// Whether to include SQL parameter values in audit records.
    /// </summary>
    public bool IncludeParameterValues { get; set; } = false;

    /// <summary>
    /// Whether to include query execution plan in audit (if available).
    /// </summary>
    public bool IncludeExecutionPlan { get; set; } = false;

    /// <summary>
    /// SQL patterns that should not be audited (e.g. monitoring queries, health checks).
    /// </summary>
    public List<string> ExcludePatterns { get; set; } = new();

    /// <summary>
    /// Validates configuration consistency.
    /// </summary>
    public void Validate()
    {
        if (MaxQueryLength < 100)
        {
            throw new InvalidOperationException("MaxQueryLength must be at least 100 bytes.");
        }
    }

    /// <summary>
    /// Checks whether a SQL query matches an exclusion pattern.
    /// </summary>
    public bool ShouldExcludeQuery(string sql)
    {
        if (string.IsNullOrEmpty(sql))
        {
            return false;
        }

        return ExcludePatterns.Any(pattern =>
            sql.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }
}
