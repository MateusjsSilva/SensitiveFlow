using FluentAssertions;
using SensitiveFlow.Tool.CiCdIntegration;
using SensitiveFlow.Tool.DiffReporting;
using SensitiveFlow.Tool.InteractiveSetup;
using SensitiveFlow.Tool.PerformanceAnalysis;
using SensitiveFlow.Tool.Scaffolding;
using Xunit;

namespace SensitiveFlow.Tool.Tests;

public class ToolEnhancementsTests
{
    // Setup Wizard Tests
    [Fact]
    public void SetupWizardOptions_DefaultValues_AreValid()
    {
        var options = new SetupWizardOptions();

        options.InteractiveMode.Should().BeTrue();
        options.SkipConfirmation.Should().BeFalse();
        options.IncludeSamples.Should().BeTrue();
        options.DatabaseSystem.Should().Be("SqlServer");
        options.EnableAuditing.Should().BeTrue();
        options.EnableRedaction.Should().BeTrue();
    }

    [Fact]
    public void SetupWizardOptions_Validate_ThrowsWhenOutputDirectoryEmpty()
    {
        var options = new SetupWizardOptions { OutputDirectory = "" };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*OutputDirectory*");
    }

    [Fact]
    public void SetupWizardOptions_Validate_ThrowsWhenDatabaseSystemInvalid()
    {
        var options = new SetupWizardOptions { DatabaseSystem = "InvalidDB", OutputDirectory = "." };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*DatabaseSystem*");
    }

    [Fact]
    public void SetupWizardOptions_Validate_SucceedsWithValidValues()
    {
        var options = new SetupWizardOptions
        {
            OutputDirectory = ".",
            DatabaseSystem = "PostgreSQL"
        };

        var act = () => options.Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void SetupWizardResult_StoresCreatedFiles()
    {
        var result = new SetupWizardResult
        {
            Success = true,
            CreatedFiles = new List<string> { "Program.cs.snippet", "Customer.cs", ".editorconfig" }
        };

        result.CreatedFiles.Should().HaveCount(3);
        result.CreatedFiles.Should().Contain("Program.cs.snippet");
    }

    [Fact]
    public void SetupWizardResult_StoresMessages()
    {
        var result = new SetupWizardResult
        {
            Success = true,
            Messages = new List<string> { "Core packages installed", "Audit configured" }
        };

        result.Messages.Should().HaveCount(2);
    }

    // CI/CD Integration Tests
    [Fact]
    public void CiCdExitCodePolicy_DefaultValues_AreValid()
    {
        var policy = new CiCdExitCodePolicy();

        policy.SuccessCode.Should().Be(0);
        policy.ConfigurationErrorCode.Should().Be(1);
        policy.ValidationFailureCode.Should().Be(2);
        policy.WarningCode.Should().Be(3);
        policy.MinimumSeverityToFail.Should().Be("Error");
    }

    [Fact]
    public void CiCdExitCodePolicy_Validate_ThrowsOnNegativeExitCode()
    {
        var policy = new CiCdExitCodePolicy { SuccessCode = -1 };

        var act = () => policy.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*SuccessCode*");
    }

    [Fact]
    public void CiCdExitCodePolicy_Validate_ThrowsOnInvalidSeverity()
    {
        var policy = new CiCdExitCodePolicy { MinimumSeverityToFail = "Verbose" };

        var act = () => policy.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*MinimumSeverityToFail*");
    }

    [Fact]
    public void CiCdExitCodePolicy_Validate_ThrowsOnInvalidReportFormat()
    {
        var policy = new CiCdExitCodePolicy { ReportFormat = "binary" };

        var act = () => policy.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*ReportFormat*");
    }

    [Fact]
    public void CiCdExitCodePolicy_Validate_SucceedsWithValidValues()
    {
        var policy = new CiCdExitCodePolicy
        {
            SuccessCode = 0,
            MinimumSeverityToFail = "Warning",
            ReportFormat = "json"
        };

        var act = () => policy.Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void GateCheckIssue_StoresIssueDetails()
    {
        var issue = new GateCheckIssue
        {
            Code = "SF001",
            Description = "Missing DataSubjectId on PersonalData entity",
            Affected = "Customer.cs",
            Recommendation = "Add DataSubjectId property",
            IsError = true,
            Severity = "Critical"
        };

        issue.Code.Should().Be("SF001");
        issue.Severity.Should().Be("Critical");
        issue.IsError.Should().BeTrue();
    }

    [Fact]
    public void CiCdGateCheckResult_CountsIssues()
    {
        var result = new CiCdGateCheckResult
        {
            Issues = new List<GateCheckIssue>
            {
                new() { IsError = true },
                new() { IsError = true },
                new() { IsError = false }
            }
        };

        result.ErrorCount.Should().Be(2);
        result.WarningCount.Should().Be(1);
    }

    // Configuration Scaffolding Tests
    [Fact]
    public void ConfigurationScaffolder_GeneratesServiceRegistration_Minimal()
    {
        var code = ConfigurationScaffolder.GenerateServiceRegistration(
            ConfigurationScaffolder.TemplateType.Minimal);

        code.Should().Contain("AddSensitiveFlowCore");
        code.Should().NotContain("AddSensitiveFlowAudit");
    }

    [Fact]
    public void ConfigurationScaffolder_GeneratesServiceRegistration_Standard()
    {
        var code = ConfigurationScaffolder.GenerateServiceRegistration(
            ConfigurationScaffolder.TemplateType.Standard, "PostgreSQL");

        code.Should().Contain("AddSensitiveFlowCore");
        code.Should().Contain("AddSensitiveFlowAudit");
        code.Should().Contain("PostgreSQL");
    }

    [Fact]
    public void ConfigurationScaffolder_GeneratesServiceRegistration_Full()
    {
        var code = ConfigurationScaffolder.GenerateServiceRegistration(
            ConfigurationScaffolder.TemplateType.Full);

        code.Should().Contain("AddSensitiveFlowCore");
        code.Should().Contain("AddSensitiveFlowJson");
        code.Should().Contain("AddSensitiveFlowRetention");
    }

    [Fact]
    public void ConfigurationScaffolder_GeneratesSampleEntity()
    {
        var code = ConfigurationScaffolder.GenerateSampleEntity("Customer");

        code.Should().Contain("class Customer");
        code.Should().Contain("DataSubjectId");
        code.Should().Contain("[PersonalData]");
        code.Should().Contain("Email");
    }

    [Fact]
    public void ConfigurationScaffolder_GeneratesDbContextConfiguration()
    {
        var code = ConfigurationScaffolder.GenerateDbContextConfiguration("MyDbContext");

        code.Should().Contain("MyDbContext");
        code.Should().Contain("OnConfiguring");
        code.Should().Contain("AddInterceptors");
    }

    [Fact]
    public void ConfigurationScaffolder_GeneratesEditorConfig()
    {
        var config = ConfigurationScaffolder.GenerateEditorConfig();

        config.Should().Contain("SF0001");
        config.Should().Contain("dotnet_diagnostic");
        config.Should().Contain("severity");
    }

    [Fact]
    public void ConfigurationScaffolder_GeneratesJsonRedactionConfig()
    {
        var code = ConfigurationScaffolder.GenerateJsonRedactionConfig();

        code.Should().Contain("JsonRedactionOptions");
        code.Should().Contain("RedactFieldNames");
        code.Should().Contain("password");
    }

    [Fact]
    public void ScaffoldingOptions_DefaultValues_AreValid()
    {
        var options = new ScaffoldingOptions();

        options.TemplateType.Should().Be(ConfigurationScaffolder.TemplateType.Standard);
        options.DatabaseSystem.Should().Be("SqlServer");
        options.IncludeSamples.Should().BeTrue();
    }

    // Diff Report Tests
    [Fact]
    public void DiffReport_CalculatesTotalChanges()
    {
        var report = new DiffReport
        {
            AddedEntities = new List<string> { "User", "Role" },
            RemovedFields = new List<FieldChange> { new() },
            ConfigurationChanges = new List<ConfigurationChange> { new(), new() }
        };

        report.TotalChanges.Should().Be(5); // 2 added entities + 1 removed field + 2 config changes
    }

    [Fact]
    public void DiffReport_DetectsBreakingChanges()
    {
        var report = new DiffReport
        {
            RemovedEntities = new List<string> { "LegacyEntity" }
        };

        report.HasBreakingChanges.Should().BeTrue();
    }

    [Fact]
    public void DiffReport_AssessesRiskLevel()
    {
        var lowRiskReport = new DiffReport();
        var highRiskReport = new DiffReport
        {
            NewIssues = new List<string> { "Issue1", "Issue2", "Issue3", "Issue4", "Issue5", "Issue6" }
        };

        lowRiskReport.GetRiskLevel().Should().Be("Low");
        highRiskReport.GetRiskLevel().Should().Be("Critical");
    }

    [Fact]
    public void FieldChange_StoresFieldMetadata()
    {
        var change = new FieldChange
        {
            EntityName = "Customer",
            FieldName = "Email",
            FieldType = "string",
            IsPersonalData = true,
            RedactionMode = "Mask"
        };

        change.EntityName.Should().Be("Customer");
        change.IsPersonalData.Should().BeTrue();
        change.RedactionMode.Should().Be("Mask");
    }

    [Fact]
    public void RedactionRuleChange_FlagsBreakingChanges()
    {
        var change = new RedactionRuleChange
        {
            FieldIdentifier = "Customer.Email",
            OldMode = "Omit",
            NewMode = "Mask",
            IsBreakingChange = true
        };

        change.IsBreakingChange.Should().BeTrue();
    }

    // Performance Analysis Tests
    [Fact]
    public void RedactionBenchmark_CalculatesOverheadPercentage()
    {
        var benchmark = new RedactionBenchmark
        {
            BaselineTimeMs = 100,
            RedactionTimeMs = 125
        };

        benchmark.OverheadPercentage.Should().Be(25);
    }

    [Fact]
    public void RedactionBenchmark_CalculatesThroughput()
    {
        var benchmark = new RedactionBenchmark
        {
            DataSize = 1000,
            BaselineTimeMs = 100,
            RedactionTimeMs = 125
        };

        benchmark.ThroughputBaseline.Should().Be(10000);
        benchmark.ThroughputWithRedaction.Should().Be(8000);
    }

    [Fact]
    public void RedactionBenchmark_CalculatesTimePerRecord()
    {
        var benchmark = new RedactionBenchmark
        {
            DataSize = 10000,
            BaselineTimeMs = 100,
            RedactionTimeMs = 110
        };

        benchmark.TimePerRecordBaseline.Should().Be(10);
        benchmark.TimePerRecordWithRedaction.Should().Be(11);
    }

    [Fact]
    public void RedactionBenchmark_DeterminesPerformanceImpactLevel()
    {
        var negligible = new RedactionBenchmark { BaselineTimeMs = 100, RedactionTimeMs = 102 };
        var critical = new RedactionBenchmark { BaselineTimeMs = 100, RedactionTimeMs = 250 };

        negligible.GetPerformanceImpactLevel().Should().Be("Negligible");
        critical.GetPerformanceImpactLevel().Should().Be("Critical");
    }

    [Fact]
    public void RedactionBenchmark_GeneratesSummary()
    {
        var benchmark = new RedactionBenchmark
        {
            BenchmarkName = "StandardBench",
            DataSize = 5000,
            SensitiveFieldCount = 3,
            BaselineTimeMs = 100,
            RedactionTimeMs = 120
        };

        var summary = benchmark.GenerateSummary();

        summary.Should().Contain("StandardBench");
        summary.Should().Contain("5000");
        summary.Should().Contain("120ms");
    }

    [Fact]
    public void BenchmarkOptions_DefaultValues_AreValid()
    {
        var options = new BenchmarkOptions();

        options.DataSize.Should().Be(10000);
        options.SensitiveFieldCount.Should().Be(5);
        options.Iterations.Should().Be(3);
        options.MeasureMemory.Should().BeTrue();
    }

    [Fact]
    public void BenchmarkOptions_Validate_ThrowsOnInvalidDataSize()
    {
        var options = new BenchmarkOptions { DataSize = 0 };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*DataSize*");
    }

    [Fact]
    public void BenchmarkOptions_Validate_ThrowsOnInvalidFormat()
    {
        var options = new BenchmarkOptions { OutputFormat = "xml" };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*OutputFormat*");
    }

    [Fact]
    public void BenchmarkOptions_Validate_SucceedsWithValidValues()
    {
        var options = new BenchmarkOptions
        {
            DataSize = 5000,
            SensitiveFieldCount = 10,
            OutputFormat = "csv"
        };

        var act = () => options.Validate();

        act.Should().NotThrow();
    }
}
