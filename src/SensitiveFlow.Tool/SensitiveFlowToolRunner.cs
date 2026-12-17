using System.Diagnostics;
using System.Reflection;
using System.Text;
using SensitiveFlow.Core.Discovery;

namespace SensitiveFlow.Tool;

/// <summary>
/// Command runner for the SensitiveFlow CLI.
/// </summary>
public static class SensitiveFlowToolRunner
{
    /// <summary>Runs the CLI command.</summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
        => Run(args, output, error, SensitiveFlowToolHost.Instance);

    internal static int Run(string[] args, TextWriter output, TextWriter error, ISensitiveFlowToolHost host)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(host);

        if (args.Length == 0)
        {
            PrintUsage(error);
            return 2;
        }

        return args[0].ToLowerInvariant() switch
        {
            "scan" => RunAnalyzeLikeCommand(args, output, error, host, printSummary: false),
            "analyze" => RunAnalyzeLikeCommand(args, output, error, host, printSummary: true),
            "report" => RunReportCommand(args, output, error, host),
            "list-types" => RunListTypesCommand(args, output, error, host),
            "list-codes" => PrintCodes(output),
            _ => PrintUsageAndReturn(error)
        };
    }

    private static int RunAnalyzeLikeCommand(
        string[] args,
        TextWriter output,
        TextWriter error,
        ISensitiveFlowToolHost host,
        bool printSummary)
    {
        var pathExitCode = ResolveInputPath(args, host, error, out var inputPath, out var outputDirectory);
        if (pathExitCode != 0)
        {
            return pathExitCode;
        }

        var analysis = Analyze(inputPath!, outputDirectory, output, error, host);
        if (analysis.ExitCode != 0 || analysis.Report is null)
        {
            return analysis.ExitCode;
        }

        if (printSummary)
        {
            PrintAnalyzeSummary(analysis.Report, output, error);
        }

        return 0;
    }

    private static int RunReportCommand(string[] args, TextWriter output, TextWriter error, ISensitiveFlowToolHost host)
    {
        var inputArg = TryGetNamedArgument(args, "--project")
            ?? TryGetNamedArgument(args, "--path")
            ?? TryGetPositionalArgument(args, 1);
        var outputArg = TryGetNamedArgument(args, "--output")
            ?? TryGetPositionalArgument(args, 2);

        if (string.IsNullOrWhiteSpace(inputArg) || string.IsNullOrWhiteSpace(outputArg))
        {
            error.WriteLine("Usage:");
            error.WriteLine("  sensitiveflow report --project <assembly-project-or-directory> --output <file.{json|md|html}>");
            return 2;
        }

        var inputPath = Path.GetFullPath(inputArg);
        if (!host.FileExists(inputPath) && !host.DirectoryExists(inputPath))
        {
            error.WriteLine($"Assembly, project, solution, or directory not found: {inputPath}");
            return 3;
        }

        var analysis = Analyze(inputPath, outputDirectory: null, output, error, host);
        if (analysis.ExitCode != 0 || analysis.Report is null)
        {
            return analysis.ExitCode;
        }

        var reportPath = Path.GetFullPath(outputArg);
        var reportDirectory = Path.GetDirectoryName(reportPath);
        if (!string.IsNullOrWhiteSpace(reportDirectory))
        {
            host.CreateDirectory(reportDirectory);
        }

        try
        {
            host.WriteAllText(reportPath, RenderReport(analysis.Report, reportPath));
        }
        catch (InvalidOperationException ex)
        {
            error.WriteLine(ex.Message);
            return 2;
        }

        output.WriteLine($"SensitiveFlow report written: {reportPath}");
        return 0;
    }

    private static int RunListTypesCommand(string[] args, TextWriter output, TextWriter error, ISensitiveFlowToolHost host)
    {
        var inputArg = TryGetNamedArgument(args, "--project")
            ?? TryGetNamedArgument(args, "--path")
            ?? TryGetPositionalArgument(args, 1);

        if (string.IsNullOrWhiteSpace(inputArg))
        {
            error.WriteLine("Usage:");
            error.WriteLine("  sensitiveflow list-types --project <assembly-project-or-directory>");
            return 2;
        }

        var inputPath = Path.GetFullPath(inputArg);
        if (!host.FileExists(inputPath) && !host.DirectoryExists(inputPath))
        {
            error.WriteLine($"Assembly, project, solution, or directory not found: {inputPath}");
            return 3;
        }

        var analysis = Analyze(inputPath, outputDirectory: null, output, error, host);
        if (analysis.ExitCode != 0 || analysis.Report is null)
        {
            return analysis.ExitCode;
        }

        PrintTypes(analysis.Report, output);
        return 0;
    }

    private static AnalysisResult Analyze(
        string inputPath,
        string? outputDirectory,
        TextWriter output,
        TextWriter error,
        ISensitiveFlowToolHost host)
    {
        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            host.CreateDirectory(outputDirectory);
        }

        EmitSourceWarnings(inputPath, error, host);

        var buildResult = TryBuildSourceInput(inputPath, output, error, host);
        if (buildResult.ExitCode != 0)
        {
            return new AnalysisResult(buildResult.ExitCode, null);
        }

        var scanPath = buildResult.ScanPath ?? inputPath;
        var assemblies = ResolveAssemblies(scanPath, host).ToArray();
        if (assemblies.Length == 0)
        {
            error.WriteLine($"No assemblies found to scan: {scanPath}");
            return new AnalysisResult(4, null);
        }

        var report = SensitiveDataDiscovery.Scan(assemblies);

        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            var jsonPath = Path.Combine(outputDirectory, "sensitiveflow-report.json");
            var markdownPath = Path.Combine(outputDirectory, "sensitiveflow-report.md");

            host.WriteAllText(jsonPath, report.ToJson());
            host.WriteAllText(markdownPath, report.ToMarkdown());

            output.WriteLine($"SensitiveFlow report written: {jsonPath}");
            output.WriteLine($"SensitiveFlow report written: {markdownPath}");
        }

        return new AnalysisResult(0, report);
    }

    private static BuildSourceResult TryBuildSourceInput(string inputPath, TextWriter output, TextWriter error, ISensitiveFlowToolHost host)
    {
        var buildTarget = ResolveBuildTarget(inputPath, host);
        if (buildTarget is null)
        {
            return new BuildSourceResult(0, null);
        }

        output.WriteLine($"Building source project before scan: {buildTarget}");
        var result = host.Build(buildTarget, TimeSpan.FromMinutes(2));
        if (!result.Started)
        {
            error.WriteLine("Failed to start dotnet build.");
            return new BuildSourceResult(5, null);
        }

        if (result.TimedOut)
        {
            error.WriteLine("dotnet build timed out.");
            return new BuildSourceResult(5, null);
        }

        if (result.ExitCode != 0)
        {
            error.WriteLine(result.StandardOutput);
            error.WriteLine(result.StandardError);
            error.WriteLine($"dotnet build failed with exit code {result.ExitCode}.");
            return new BuildSourceResult(5, null);
        }

        var scanPath = host.DirectoryExists(inputPath)
            ? inputPath
            : Path.GetDirectoryName(buildTarget);

        return new BuildSourceResult(0, scanPath);
    }

    private static string? ResolveBuildTarget(string inputPath, ISensitiveFlowToolHost host)
    {
        if (host.FileExists(inputPath))
        {
            var extension = Path.GetExtension(inputPath);
            return extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".sln", StringComparison.OrdinalIgnoreCase)
                || extension.Equals(".slnx", StringComparison.OrdinalIgnoreCase)
                ? inputPath
                : null;
        }

        if (!host.DirectoryExists(inputPath))
        {
            return null;
        }

        var solution = host.EnumerateFiles(inputPath, "*.slnx", SearchOption.TopDirectoryOnly)
            .Concat(host.EnumerateFiles(inputPath, "*.sln", SearchOption.TopDirectoryOnly))
            .FirstOrDefault();
        if (solution is not null)
        {
            return solution;
        }

        var projects = host.EnumerateFiles(inputPath, "*.csproj", SearchOption.TopDirectoryOnly).ToArray();
        return projects.Length == 1 ? projects[0] : null;
    }

    private static int ResolveInputPath(
        string[] args,
        ISensitiveFlowToolHost host,
        TextWriter error,
        out string? inputPath,
        out string? outputDirectory)
    {
        var inputArg = TryGetNamedArgument(args, "--project")
            ?? TryGetNamedArgument(args, "--path")
            ?? TryGetPositionalArgument(args, 1);

        if (string.IsNullOrWhiteSpace(inputArg))
        {
            PrintUsage(error);
            inputPath = null;
            outputDirectory = null;
            return 2;
        }

        inputPath = Path.GetFullPath(inputArg);
        if (!host.FileExists(inputPath) && !host.DirectoryExists(inputPath))
        {
            error.WriteLine($"Assembly, project, solution, or directory not found: {inputPath}");
            outputDirectory = null;
            return 3;
        }

        var outputArg = TryGetNamedArgument(args, "--output-directory")
            ?? TryGetNamedArgument(args, "--out")
            ?? TryGetLegacyScanOutputArgument(args);

        outputDirectory = string.IsNullOrWhiteSpace(outputArg)
            ? host.CurrentDirectory
            : Path.GetFullPath(outputArg);
        return 0;
    }

    private static string? TryGetNamedArgument(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static string? TryGetPositionalArgument(string[] args, int index)
        => args.Length > index && !args[index].StartsWith("--", StringComparison.Ordinal) ? args[index] : null;

    private static string? TryGetLegacyScanOutputArgument(string[] args)
    {
        return args.Length >= 3
            && string.Equals(args[0], "scan", StringComparison.OrdinalIgnoreCase)
            && !args[1].StartsWith("--", StringComparison.Ordinal)
            && !args[2].StartsWith("--", StringComparison.Ordinal)
                ? args[2]
                : null;
    }

    private static void EmitSourceWarnings(string inputPath, TextWriter error, ISensitiveFlowToolHost host)
    {
        foreach (var sourceFile in ResolveSourceFiles(inputPath, host))
        {
            WarnIfInMemoryOutboxIsNotDebugOnly(sourceFile, error, host);
        }
    }

    private static IEnumerable<string> ResolveSourceFiles(string inputPath, ISensitiveFlowToolHost host)
    {
        var root = host.FileExists(inputPath)
            ? Path.GetDirectoryName(inputPath)
            : inputPath;

        if (root is null || !host.DirectoryExists(root))
        {
            yield break;
        }

        foreach (var file in host.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            yield return file;
        }
    }

    private static void WarnIfInMemoryOutboxIsNotDebugOnly(string sourceFile, TextWriter error, ISensitiveFlowToolHost host)
    {
        var conditionalStack = new Stack<bool>();
        var lines = host.ReadLines(sourceFile);
        var lineNumber = 0;

        foreach (var rawLine in lines)
        {
            lineNumber++;
            var line = rawLine.Trim();

            if (line.StartsWith("#if", StringComparison.Ordinal))
            {
                conditionalStack.Push(line.Contains("DEBUG", StringComparison.Ordinal) && !line.Contains("!DEBUG", StringComparison.Ordinal));
            }
            else if (line.StartsWith("#else", StringComparison.Ordinal) && conditionalStack.Count > 0)
            {
                conditionalStack.Push(!conditionalStack.Pop());
            }
            else if (line.StartsWith("#endif", StringComparison.Ordinal) && conditionalStack.Count > 0)
            {
                conditionalStack.Pop();
            }

            if (!conditionalStack.Contains(true) && rawLine.Contains("AddInMemoryAuditOutbox(", StringComparison.Ordinal))
            {
                error.WriteLine($"SF-CLI-001: AddInMemoryAuditOutbox() found outside #if DEBUG: {sourceFile}:{lineNumber}");
            }
        }
    }

    private static IEnumerable<Assembly> ResolveAssemblies(string inputPath, ISensitiveFlowToolHost host)
    {
        if (host.FileExists(inputPath))
        {
            yield return host.LoadAssembly(inputPath);
            yield break;
        }

        foreach (var file in host.EnumerateFiles(inputPath, "*.dll", SearchOption.AllDirectories)
            .Where(static p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)))
        {
            Assembly assembly;
            try
            {
                assembly = host.LoadAssembly(file);
            }
            catch (BadImageFormatException)
            {
                continue;
            }

            yield return assembly;
        }
    }

    private static string RenderReport(SensitiveDataDiscoveryReport report, string reportPath)
    {
        var extension = Path.GetExtension(reportPath);

        if (extension.Equals(".json", StringComparison.OrdinalIgnoreCase))
        {
            return report.ToJson();
        }

        if (extension.Equals(".md", StringComparison.OrdinalIgnoreCase))
        {
            return report.ToMarkdown();
        }

        if (extension.Equals(".html", StringComparison.OrdinalIgnoreCase))
        {
            return ToHtml(report);
        }

        throw new InvalidOperationException($"Unsupported report format: {extension}. Use .json, .md, or .html.");
    }

    private static string ToHtml(SensitiveDataDiscoveryReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"en\">");
        sb.AppendLine("<head><meta charset=\"utf-8\"><title>SensitiveFlow Report</title></head>");
        sb.AppendLine("<body>");
        sb.AppendLine("<h1>SensitiveFlow Report</h1>");
        sb.AppendLine("<table border=\"1\" cellspacing=\"0\" cellpadding=\"6\">");
        sb.AppendLine("<thead><tr><th>Member</th><th>Annotation</th><th>Category</th><th>Sensitivity</th><th>Retention</th></tr></thead>");
        sb.AppendLine("<tbody>");

        foreach (var entry in report.Entries)
        {
            var category = entry.Category?.ToString()
                ?? entry.SensitiveCategory?.ToString()
                ?? "Other";
            var retention = entry.RetentionPolicy is null
                ? string.Empty
                : $"{entry.RetentionYears.GetValueOrDefault()}y {entry.RetentionMonths.GetValueOrDefault()}m / {entry.RetentionPolicy}";

            sb.Append("<tr><td>")
                .Append(HtmlEncode($"{entry.TypeName}.{entry.MemberName}"))
                .Append("</td><td>")
                .Append(HtmlEncode(entry.Annotation))
                .Append("</td><td>")
                .Append(HtmlEncode(category))
                .Append("</td><td>")
                .Append(HtmlEncode(entry.Sensitivity.ToString()))
                .Append("</td><td>")
                .Append(HtmlEncode(retention))
                .AppendLine("</td></tr>");
        }

        sb.AppendLine("</tbody></table></body></html>");
        return sb.ToString();
    }

    private static string HtmlEncode(string value)
        => value.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal);

    private static void PrintAnalyzeSummary(SensitiveDataDiscoveryReport report, TextWriter output, TextWriter error)
    {
        output.WriteLine($"Sensitive types discovered: {report.Entries.Select(static e => e.TypeName).Distinct(StringComparer.Ordinal).Count()}");
        output.WriteLine($"Sensitive members discovered: {report.Entries.Count}");

        foreach (var group in report.Entries.GroupBy(static entry => entry.Annotation, StringComparer.Ordinal).OrderBy(static group => group.Key, StringComparer.Ordinal))
        {
            output.WriteLine($"  {group.Key}: {group.Count()}");
        }

        if (report.Entries.Count == 0)
        {
            error.WriteLine("No SensitiveFlow annotations were discovered.");
        }
    }

    private static void PrintTypes(SensitiveDataDiscoveryReport report, TextWriter output)
    {
        foreach (var typeGroup in report.Entries.GroupBy(static e => e.TypeName, StringComparer.Ordinal).OrderBy(static g => g.Key, StringComparer.Ordinal))
        {
            output.WriteLine(typeGroup.Key);

            foreach (var entry in typeGroup.OrderBy(static e => e.MemberName, StringComparer.Ordinal))
            {
                var category = entry.Category?.ToString()
                    ?? entry.SensitiveCategory?.ToString()
                    ?? "Other";
                var retention = entry.RetentionPolicy is null
                    ? string.Empty
                    : $" | retention={entry.RetentionYears.GetValueOrDefault()}y {entry.RetentionMonths.GetValueOrDefault()}m / {entry.RetentionPolicy}";

                output.WriteLine($"  - {entry.MemberName} [{entry.Annotation}] category={category} sensitivity={entry.Sensitivity}{retention}");
            }

            output.WriteLine();
        }
    }

    private static void PrintUsage(TextWriter error)
    {
        error.WriteLine("Usage:");
        error.WriteLine("  sensitiveflow scan <assembly-project-or-directory> [output-directory]");
        error.WriteLine("  sensitiveflow analyze --project <assembly-project-or-directory> [--output-directory <directory>]");
        error.WriteLine("  sensitiveflow report --project <assembly-project-or-directory> --output <file.{json|md|html}>");
        error.WriteLine("  sensitiveflow list-types --project <assembly-project-or-directory>");
        error.WriteLine("  sensitiveflow list-codes");
    }

    private static int PrintUsageAndReturn(TextWriter error)
    {
        PrintUsage(error);
        return 2;
    }

    private sealed record BuildSourceResult(int ExitCode, string? ScanPath);
    private sealed record AnalysisResult(int ExitCode, SensitiveDataDiscoveryReport? Report);

    /// <summary>
    /// Prints every documented SensitiveFlow diagnostic code with severity and one-line summary.
    /// Source of truth for the codes is the source files in <c>SensitiveFlow.Diagnostics</c>; we
    /// keep the list here too because the CLI ships without a runtime dependency on Diagnostics -
    /// users running the tool against a built solution may not have it loaded.
    /// </summary>
    private static int PrintCodes(TextWriter output)
    {
        output.WriteLine("SensitiveFlow diagnostic codes");
        output.WriteLine("==============================");
        output.WriteLine();
        output.WriteLine("SF-CONFIG-*** - configuration validator (run via services.ValidateSensitiveFlow())");
        output.WriteLine("---------------------------------------------------------------------------------");
        output.WriteLine("SF-CONFIG-001  Error    No IAuditStore registered (when RequireAuditStore=true)");
        output.WriteLine("SF-CONFIG-002  Error    No durable ITokenStore registered (when RequireTokenStore=true)");
        output.WriteLine("SF-CONFIG-003  Warning  IPseudonymizer registered without ITokenStore (reversible only)");
        output.WriteLine("SF-CONFIG-004  Warning  JsonRedaction required but JsonRedactionOptions not found");
        output.WriteLine("SF-CONFIG-005  Warning  Retention required but no retention services detected");
        output.WriteLine("SF-CONFIG-006  Warning  Policies require audit but no IAuditStore found");
        output.WriteLine("SF-CONFIG-007  Warning  Policies configure JSON redaction but JsonRedactionOptions missing");
        output.WriteLine("SF-CONFIG-008  Warning  Policies configure log masking but ISensitiveValueRedactor missing");
        output.WriteLine("SF-CONFIG-009  Warning  EF Core interceptor registered without IAuditStore");
        output.WriteLine("SF-CONFIG-010  Warning  Retention annotations found without RetentionExecutor/handlers");
        output.WriteLine("SF-CONFIG-011  Warning  ASP.NET Core services registered but UseSensitiveFlowAudit() missing");
        output.WriteLine("SF-CONFIG-012  Warning  Audit middleware ran after authentication");
        output.WriteLine("SF-CONFIG-013  Warning  In-memory audit outbox configured outside Development");
        output.WriteLine("SF-CONFIG-014  Error    IDurableAuditOutbox registered without IAuditOutboxPublisher");
        output.WriteLine("SF-CONFIG-015  Warning  Property declares Pseudonymize but no IPseudonymizer is registered");
        output.WriteLine("SF-CONFIG-FAIL Error    Thrown by ValidateSensitiveFlow() when any error diagnostics fire");
        output.WriteLine();
        output.WriteLine("SF-DI-*** - DI conflict detector (run by AddSensitiveFlowWeb, logged via IStartupFilter)");
        output.WriteLine("-----------------------------------------------------------------------------------------");
        output.WriteLine("SF-DI-001      Warning  Pre-existing IPseudonymizer registration found (TryAdd skipped)");
        output.WriteLine("SF-DI-002      Info     Pre-existing IConnectionMultiplexer reused (recommended pattern)");
        output.WriteLine("SF-DI-003      Warning  Pre-existing IAuditContext WILL BE REPLACED by HttpAuditContext");
        output.WriteLine();
        output.WriteLine("SF-CLI-*** - CLI scan");
        output.WriteLine("---------------------");
        output.WriteLine("SF-CLI-001     Warning  AddInMemoryAuditOutbox() found outside #if DEBUG");
        output.WriteLine();
        output.WriteLine("SF1010-1012 - Roslyn analyzer (compile-time)");
        output.WriteLine("--------------------------------------------");
        output.WriteLine("SF1010         Warning  AddEfCoreAuditOutbox before AddEfCoreAuditStore in same method");
        output.WriteLine("SF1011         Warning  AddCachingTokenStore before AddTokenStore in same method");
        output.WriteLine("SF1012         Warning  AddAuditStoreRetry before AddAuditStore in same method");
        return 0;
    }
}

internal interface ISensitiveFlowToolHost
{
    string CurrentDirectory { get; }

    bool FileExists(string path);

    bool DirectoryExists(string path);

    void CreateDirectory(string path);

    IEnumerable<string> EnumerateFiles(string path, string searchPattern, SearchOption searchOption);

    IEnumerable<string> ReadLines(string path);

    void WriteAllText(string path, string contents);

    Assembly LoadAssembly(string path);

    SensitiveFlowToolBuildResult Build(string buildTarget, TimeSpan timeout);
}

internal sealed record SensitiveFlowToolBuildResult(
    bool Started,
    bool TimedOut,
    int ExitCode,
    string StandardOutput,
    string StandardError);

internal sealed class SensitiveFlowToolHost : ISensitiveFlowToolHost
{
    public static SensitiveFlowToolHost Instance { get; } = new();

    public string CurrentDirectory => Directory.GetCurrentDirectory();

    public bool FileExists(string path) => File.Exists(path);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public IEnumerable<string> EnumerateFiles(string path, string searchPattern, SearchOption searchOption)
        => Directory.EnumerateFiles(path, searchPattern, searchOption);

    public IEnumerable<string> ReadLines(string path) => File.ReadLines(path);

    public void WriteAllText(string path, string contents) => File.WriteAllText(path, contents);

    public Assembly LoadAssembly(string path) => Assembly.LoadFrom(path);

    public SensitiveFlowToolBuildResult Build(string buildTarget, TimeSpan timeout)
    {
        var psi = new ProcessStartInfo("dotnet", $"build \"{buildTarget}\" -c Release --nologo")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        using var process = Process.Start(psi);
        if (process is null)
        {
            return new SensitiveFlowToolBuildResult(false, false, 5, string.Empty, string.Empty);
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(timeout))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }

            return new SensitiveFlowToolBuildResult(true, true, 5, string.Empty, string.Empty);
        }

        return new SensitiveFlowToolBuildResult(
            true,
            false,
            process.ExitCode,
            stdoutTask.GetAwaiter().GetResult(),
            stderrTask.GetAwaiter().GetResult());
    }
}
