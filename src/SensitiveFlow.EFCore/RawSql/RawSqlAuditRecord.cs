namespace SensitiveFlow.EFCore.RawSql;

/// <summary>
/// Represents an audit record for a raw SQL command execution.
/// </summary>
public class RawSqlAuditRecord
{
    /// <summary>
    /// Unique identifier for this audit record.
    /// </summary>
    public string RecordId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// The SQL command that was executed.
    /// </summary>
    public string CommandText { get; set; } = null!;

    /// <summary>
    /// Type of SQL command (SELECT, INSERT, UPDATE, DELETE, etc).
    /// </summary>
    public string CommandType { get; set; } = null!;

    /// <summary>
    /// Number of rows affected by the command.
    /// </summary>
    public int RowsAffected { get; set; }

    /// <summary>
    /// SQL parameter names and values (if IncludeParameterValues enabled).
    /// </summary>
    public Dictionary<string, object?> Parameters { get; set; } = new();

    /// <summary>
    /// Execution duration in milliseconds.
    /// </summary>
    public long ExecutionDurationMs { get; set; }

    /// <summary>
    /// Whether the command executed successfully.
    /// </summary>
    public bool IsSuccessful { get; set; }

    /// <summary>
    /// Error message if execution failed.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Exception details if execution failed.
    /// </summary>
    public string? ExceptionDetails { get; set; }

    /// <summary>
    /// Database connection string (masked for security).
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Actor ID who executed the command (from IAuditContext).
    /// </summary>
    public string? ActorId { get; set; }

    /// <summary>
    /// Timestamp when command was executed.
    /// </summary>
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Execution plan details (if IncludeExecutionPlan enabled).
    /// </summary>
    public string? ExecutionPlan { get; set; }

    /// <summary>
    /// Count of parameters in the command.
    /// </summary>
    public int ParameterCount => Parameters.Count;

    /// <summary>
    /// Gets query hash for deduplication/correlation.
    /// </summary>
    public string GetQueryHash()
    {
        var normalized = System.Text.RegularExpressions.Regex.Replace(
            CommandText ?? "",
            @"\d+|'[^']*'|""[^""]*""",
            "?"
        );
        using var sha = System.Security.Cryptography.SHA256.Create();
        var hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash)[..16];
    }
}
