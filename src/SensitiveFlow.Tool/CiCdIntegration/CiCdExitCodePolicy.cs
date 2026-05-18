namespace SensitiveFlow.Tool.CiCdIntegration;

/// <summary>
/// Configures exit code behavior for CI/CD pipeline integration.
/// </summary>
public class CiCdExitCodePolicy
{
    /// <summary>
    /// Exit code for success (default: 0).
    /// </summary>
    public int SuccessCode { get; set; } = 0;

    /// <summary>
    /// Exit code for configuration issues (default: 1).
    /// </summary>
    public int ConfigurationErrorCode { get; set; } = 1;

    /// <summary>
    /// Exit code for validation failures (default: 2).
    /// </summary>
    public int ValidationFailureCode { get; set; } = 2;

    /// <summary>
    /// Exit code for warnings (if FailOnWarning is true).
    /// </summary>
    public int WarningCode { get; set; } = 3;

    /// <summary>
    /// Whether warnings should be treated as failures.
    /// </summary>
    public bool FailOnWarning { get; set; } = false;

    /// <summary>
    /// Minimum severity level to fail the build (Info, Warning, Error).
    /// </summary>
    public string MinimumSeverityToFail { get; set; } = "Error";

    /// <summary>
    /// Whether to generate a summary report file on failure.
    /// </summary>
    public bool GenerateFailureReport { get; set; } = true;

    /// <summary>
    /// Report format (json, xml, html, markdown).
    /// </summary>
    public string ReportFormat { get; set; } = "json";

    /// <summary>
    /// Output path for failure report.
    /// </summary>
    public string? FailureReportPath { get; set; }

    /// <summary>
    /// Validates configuration consistency.
    /// </summary>
    public void Validate()
    {
        if (SuccessCode < 0)
        {
            throw new InvalidOperationException("SuccessCode must be >= 0.");
        }
        if (ConfigurationErrorCode < 0 || ValidationFailureCode < 0 || WarningCode < 0)
        {
            throw new InvalidOperationException("Exit codes must be >= 0.");
        }

        var validSeverities = new[] { "Info", "Warning", "Error" };
        if (!validSeverities.Contains(MinimumSeverityToFail))
        {
            throw new InvalidOperationException(
                $"Invalid MinimumSeverityToFail. Must be one of: {string.Join(", ", validSeverities)}");
        }

        var validFormats = new[] { "json", "xml", "html", "markdown" };
        if (!validFormats.Contains(ReportFormat.ToLowerInvariant()))
        {
            throw new InvalidOperationException(
                $"Invalid ReportFormat. Must be one of: {string.Join(", ", validFormats)}");
        }
    }
}

/// <summary>
/// Represents the result of a CI/CD gate check.
/// </summary>
public class CiCdGateCheckResult
{
    /// <summary>
    /// Whether the gate passed.
    /// </summary>
    public bool Passed { get; set; }

    /// <summary>
    /// Exit code to return to CI/CD pipeline.
    /// </summary>
    public int ExitCode { get; set; }

    /// <summary>
    /// Summary message for pipeline logs.
    /// </summary>
    public string Message { get; set; } = null!;

    /// <summary>
    /// Issues found (errors and warnings).
    /// </summary>
    public List<GateCheckIssue> Issues { get; set; } = new();

    /// <summary>
    /// Number of errors found.
    /// </summary>
    public int ErrorCount => Issues.Count(i => i.IsError);

    /// <summary>
    /// Number of warnings found.
    /// </summary>
    public int WarningCount => Issues.Count(i => !i.IsError);
}

/// <summary>
/// Represents a single issue found during gate check.
/// </summary>
public class GateCheckIssue
{
    /// <summary>
    /// Issue code (e.g., SF001, SF002).
    /// </summary>
    public string Code { get; set; } = null!;

    /// <summary>
    /// Human-readable description.
    /// </summary>
    public string Description { get; set; } = null!;

    /// <summary>
    /// Affected file or component.
    /// </summary>
    public string? Affected { get; set; }

    /// <summary>
    /// Recommended fix.
    /// </summary>
    public string? Recommendation { get; set; }

    /// <summary>
    /// Whether this is an error (vs warning).
    /// </summary>
    public bool IsError { get; set; } = true;

    /// <summary>
    /// Severity level (Critical, High, Medium, Low).
    /// </summary>
    public string Severity { get; set; } = "High";
}
