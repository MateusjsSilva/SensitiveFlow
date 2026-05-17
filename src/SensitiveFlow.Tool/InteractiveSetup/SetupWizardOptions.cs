namespace SensitiveFlow.Tool.InteractiveSetup;

/// <summary>
/// Configuration options for the interactive setup wizard.
/// </summary>
public class SetupWizardOptions
{
    /// <summary>
    /// Whether to enable interactive mode.
    /// </summary>
    public bool InteractiveMode { get; set; } = true;

    /// <summary>
    /// Whether to skip confirmation prompts and use defaults.
    /// </summary>
    public bool SkipConfirmation { get; set; } = false;

    /// <summary>
    /// Output directory for generated files.
    /// </summary>
    public string OutputDirectory { get; set; } = ".";

    /// <summary>
    /// Whether to include sample entities.
    /// </summary>
    public bool IncludeSamples { get; set; } = true;

    /// <summary>
    /// Target database system (SqlServer, PostgreSQL, SQLite, MySQL).
    /// </summary>
    public string DatabaseSystem { get; set; } = "SqlServer";

    /// <summary>
    /// Whether to enable audit logging.
    /// </summary>
    public bool EnableAuditing { get; set; } = true;

    /// <summary>
    /// Whether to enable redaction.
    /// </summary>
    public bool EnableRedaction { get; set; } = true;

    /// <summary>
    /// Validates configuration consistency.
    /// </summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(OutputDirectory))
        {
            throw new InvalidOperationException("OutputDirectory cannot be empty.");
        }
        if (!System.IO.Directory.Exists(OutputDirectory))
        {
            throw new InvalidOperationException($"OutputDirectory '{OutputDirectory}' does not exist.");
        }

        var validDatabases = new[] { "SqlServer", "PostgreSQL", "SQLite", "MySQL" };
        if (!validDatabases.Contains(DatabaseSystem))
        {
            throw new InvalidOperationException(
                $"Invalid DatabaseSystem. Supported: {string.Join(", ", validDatabases)}");
        }
    }
}

/// <summary>
/// Result of the setup wizard execution.
/// </summary>
public class SetupWizardResult
{
    /// <summary>
    /// Whether the setup completed successfully.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Configuration options that were applied.
    /// </summary>
    public SetupWizardOptions AppliedOptions { get; set; } = null!;

    /// <summary>
    /// Files created during setup.
    /// </summary>
    public List<string> CreatedFiles { get; set; } = new();

    /// <summary>
    /// Configuration changes made.
    /// </summary>
    public List<string> ConfigurationChanges { get; set; } = new();

    /// <summary>
    /// Error message if setup failed.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Warnings or informational messages.
    /// </summary>
    public List<string> Messages { get; set; } = new();

    /// <summary>
    /// Summary of next steps for user.
    /// </summary>
    public string? NextSteps { get; set; }
}
