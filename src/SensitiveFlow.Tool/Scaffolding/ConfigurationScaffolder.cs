namespace SensitiveFlow.Tool.Scaffolding;

/// <summary>
/// Generates boilerplate configuration code for SensitiveFlow setup.
/// </summary>
public class ConfigurationScaffolder
{
    /// <summary>
    /// Supported template types for scaffolding.
    /// </summary>
    public enum TemplateType
    {
        /// <summary>
        /// Minimal configuration (audit only).
        /// </summary>
        Minimal = 0,

        /// <summary>
        /// Standard configuration (audit + redaction).
        /// </summary>
        Standard = 1,

        /// <summary>
        /// Full configuration (all features).
        /// </summary>
        Full = 2,

        /// <summary>
        /// Custom/advanced configuration.
        /// </summary>
        Custom = 3
    }

    /// <summary>
    /// Generates a service registration template.
    /// </summary>
    public static string GenerateServiceRegistration(TemplateType template, string databaseSystem = "SqlServer")
    {
        var code = new System.Text.StringBuilder();
        code.AppendLine("// Add to Program.cs or startup configuration");
        code.AppendLine();
        code.AppendLine("var builder = WebApplication.CreateBuilder(args);");
        code.AppendLine();
        code.AppendLine("// SensitiveFlow Services");
        code.AppendLine("builder.Services.AddSensitiveFlowCore();");

        if (template >= TemplateType.Standard)
        {
            code.AppendLine("builder.Services.AddSensitiveFlowAudit();");
            code.AppendLine("builder.Services.AddSensitiveFlowEFCore();");
            code.AppendLine($"// Configure for {databaseSystem}");
            code.AppendLine("builder.Services.AddEfCoreAuditStore<YourDbContext>();");
        }

        if (template >= TemplateType.Full)
        {
            code.AppendLine("builder.Services.AddSensitiveFlowJson();");
            code.AppendLine("builder.Services.AddSensitiveFlowAspNetCore();");
            code.AppendLine("builder.Services.AddSensitiveFlowRetention();");
            code.AppendLine("builder.Services.AddSensitiveFlowDiagnostics();");
        }

        code.AppendLine();
        code.AppendLine("// Add other services...");
        code.AppendLine("builder.Services.AddControllers();");
        code.AppendLine();
        code.AppendLine("var app = builder.Build();");
        code.AppendLine("app.MapControllers();");
        code.AppendLine("app.Run();");

        return code.ToString();
    }

    /// <summary>
    /// Generates a sample entity with sensitive data attributes.
    /// </summary>
    public static string GenerateSampleEntity(string entityName = "Customer")
    {
        var code = new System.Text.StringBuilder();
        code.AppendLine("using SensitiveFlow;");
        code.AppendLine();
        code.AppendLine($"public class {entityName}");
        code.AppendLine("{");
        code.AppendLine("    public int Id { get; set; }");
        code.AppendLine();
        code.AppendLine("    /// <summary>");
        code.AppendLine("    /// Data subject identifier for GDPR compliance.");
        code.AppendLine("    /// </summary>");
        code.AppendLine("    public required string DataSubjectId { get; set; }");
        code.AppendLine();
        code.AppendLine("    [PersonalData]");
        code.AppendLine("    public string FirstName { get; set; } = null!;");
        code.AppendLine();
        code.AppendLine("    [PersonalData]");
        code.AppendLine("    public string LastName { get; set; } = null!;");
        code.AppendLine();
        code.AppendLine("    [PersonalData]");
        code.AppendLine("    public string Email { get; set; } = null!;");
        code.AppendLine();
        code.AppendLine("    [PersonalData]");
        code.AppendLine("    public string? Phone { get; set; }");
        code.AppendLine();
        code.AppendLine("    [SensitiveData]");
        code.AppendLine("    public string? InternalNotes { get; set; }");
        code.AppendLine("}");

        return code.ToString();
    }

    /// <summary>
    /// Generates DbContext configuration snippet.
    /// </summary>
    public static string GenerateDbContextConfiguration(string dbContextName = "AppDbContext")
    {
        var code = new System.Text.StringBuilder();
        code.AppendLine("public class " + dbContextName + " : DbContext");
        code.AppendLine("{");
        code.AppendLine("    public DbSet<Customer> Customers { get; set; } = null!;");
        code.AppendLine("    public DbSet<Order> Orders { get; set; } = null!;");
        code.AppendLine();
        code.AppendLine("    public override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)");
        code.AppendLine("    {");
        code.AppendLine("        optionsBuilder");
        code.AppendLine("            .UseSqlServer(connectionString)");
        code.AppendLine("            .AddInterceptors(");
        code.AppendLine("                serviceProvider.GetRequiredService<SensitiveDataAuditInterceptor>(),");
        code.AppendLine("                serviceProvider.GetRequiredService<SensitiveBulkOperationsGuardInterceptor>()");
        code.AppendLine("            );");
        code.AppendLine("    }");
        code.AppendLine("}");

        return code.ToString();
    }

    /// <summary>
    /// Generates an .editorconfig snippet for analyzer rules.
    /// </summary>
    public static string GenerateEditorConfig()
    {
        var config = new System.Text.StringBuilder();
        config.AppendLine("# SensitiveFlow Analyzer Rules");
        config.AppendLine();
        config.AppendLine("[*.cs]");
        config.AppendLine("# SF0001: Require DataSubjectId on PersonalData entities");
        config.AppendLine("dotnet_diagnostic.SF0001.severity = error");
        config.AppendLine();
        config.AppendLine("# SF0002: Require redaction rules on sensitive properties");
        config.AppendLine("dotnet_diagnostic.SF0002.severity = warning");
        config.AppendLine();
        config.AppendLine("# SF0003: Audit context must be injected");
        config.AppendLine("dotnet_diagnostic.SF0003.severity = error");
        config.AppendLine();
        config.AppendLine("# SF0004: Unaudited bulk operations");
        config.AppendLine("dotnet_diagnostic.SF0004.severity = warning");

        return config.ToString();
    }

    /// <summary>
    /// Generates JSON redaction configuration example.
    /// </summary>
    public static string GenerateJsonRedactionConfig()
    {
        var code = new System.Text.StringBuilder();
        code.AppendLine("var options = new JsonRedactionOptions();");
        code.AppendLine();
        code.AppendLine("// Configure redaction for specific field names");
        code.AppendLine("options.RedactFieldNames(");
        code.AppendLine("    \"password\", \"ssn\", \"creditCard\", \"apiKey\",");
        code.AppendLine("    \"accessToken\", \"secret\"");
        code.AppendLine(");");
        code.AppendLine();
        code.AppendLine("// Different redaction levels by output context");
        code.AppendLine("options.SetDefaultRedactionMode(JsonRedactionMode.Mask);");
        code.AppendLine("options.SetRedactionMode(JsonRedactionMode.Omit, \"Logs\");");
        code.AppendLine("options.SetRedactionMode(JsonRedactionMode.None, \"InternalApi\");");
        code.AppendLine();
        code.AppendLine("builder.Services.Configure<JsonSerializerOptions>(options =>");
        code.AppendLine("    options.Converters.Add(new SensitiveDataJsonConverter(sensitiveFieldsConfig)");
        code.AppendLine(");");

        return code.ToString();
    }
}

/// <summary>
/// Configuration scaffolding options.
/// </summary>
public class ScaffoldingOptions
{
    /// <summary>
    /// Template type to use.
    /// </summary>
    public ConfigurationScaffolder.TemplateType TemplateType { get; set; } = ConfigurationScaffolder.TemplateType.Standard;

    /// <summary>
    /// Target database system.
    /// </summary>
    public string DatabaseSystem { get; set; } = "SqlServer";

    /// <summary>
    /// Whether to generate sample entities.
    /// </summary>
    public bool IncludeSamples { get; set; } = true;

    /// <summary>
    /// Output directory for generated files.
    /// </summary>
    public string OutputDirectory { get; set; } = ".";

    /// <summary>
    /// Namespace for generated classes.
    /// </summary>
    public string TargetNamespace { get; set; } = "MyApp.Domain";

    /// <summary>
    /// Whether to overwrite existing files.
    /// </summary>
    public bool OverwriteExisting { get; set; } = false;
}
