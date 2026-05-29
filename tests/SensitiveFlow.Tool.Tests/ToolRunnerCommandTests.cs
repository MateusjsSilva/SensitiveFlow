using System.Reflection;
using FluentAssertions;
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;

namespace SensitiveFlow.Tool.Tests;

public sealed class ToolRunnerCommandTests
{
    [Fact]
    public void Analyze_PrintsSummary_And_Writes_DefaultReports()
    {
        var host = new FakeToolHost();
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = SensitiveFlowToolRunner.Run(
            ["analyze", "--project", host.AssemblyPath],
            output,
            error,
            host);

        exitCode.Should().Be(0);
        output.ToString().Should().Contain("Sensitive types discovered:");
        output.ToString().Should().Contain(nameof(PersonalDataAttribute));
        host.WrittenFiles.Keys.Should().Contain(Path.Combine(host.CurrentDirectory, "sensitiveflow-report.json"));
        host.WrittenFiles.Keys.Should().Contain(Path.Combine(host.CurrentDirectory, "sensitiveflow-report.md"));
    }

    [Fact]
    public void ListTypes_PrintsGroupedMembers()
    {
        var host = new FakeToolHost();
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = SensitiveFlowToolRunner.Run(
            ["list-types", "--project", host.AssemblyPath],
            output,
            error,
            host);

        exitCode.Should().Be(0);
        output.ToString().Should().Contain(nameof(SampleSensitiveType));
        output.ToString().Should().Contain("Email");
        output.ToString().Should().Contain("TaxId");
    }

    [Fact]
    public void Report_Writes_Html_Report()
    {
        var host = new FakeToolHost();
        var output = new StringWriter();
        var error = new StringWriter();
        var reportPath = Path.Combine(host.CurrentDirectory, "compliance.html");

        var exitCode = SensitiveFlowToolRunner.Run(
            ["report", "--project", host.AssemblyPath, "--output", reportPath],
            output,
            error,
            host);

        exitCode.Should().Be(0);
        host.WrittenFiles.Should().ContainKey(reportPath);
        host.WrittenFiles[reportPath].Should().Contain("<html");
        host.WrittenFiles[reportPath].Should().Contain("SampleSensitiveType.Email");
    }

    [Fact]
    public void Report_Rejects_Unsupported_Format()
    {
        var host = new FakeToolHost();
        var output = new StringWriter();
        var error = new StringWriter();

        var exitCode = SensitiveFlowToolRunner.Run(
            ["report", "--project", host.AssemblyPath, "--output", Path.Combine(host.CurrentDirectory, "report.txt")],
            output,
            error,
            host);

        exitCode.Should().Be(2);
        error.ToString().Should().Contain("Unsupported report format");
    }

    private sealed class FakeToolHost : ISensitiveFlowToolHost
    {
        public FakeToolHost()
        {
            CurrentDirectory = Path.Combine(Path.GetTempPath(), "SensitiveFlow.Tool.Tests");
            AssemblyPath = Path.Combine(CurrentDirectory, "sample.dll");
        }

        public string CurrentDirectory { get; }

        public string AssemblyPath { get; }

        public Dictionary<string, string> WrittenFiles { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool FileExists(string path)
            => string.Equals(path, AssemblyPath, StringComparison.OrdinalIgnoreCase);

        public bool DirectoryExists(string path)
            => string.Equals(path, CurrentDirectory, StringComparison.OrdinalIgnoreCase);

        public void CreateDirectory(string path)
        {
        }

        public IEnumerable<string> EnumerateFiles(string path, string searchPattern, SearchOption searchOption)
            => [];

        public IEnumerable<string> ReadLines(string path)
            => [];

        public void WriteAllText(string path, string contents)
            => WrittenFiles[path] = contents;

        public Assembly LoadAssembly(string path)
            => typeof(SampleSensitiveType).Assembly;

        public SensitiveFlowToolBuildResult Build(string buildTarget, TimeSpan timeout)
            => new(true, false, 0, string.Empty, string.Empty);
    }

    private sealed class SampleSensitiveType
    {
        [PersonalData(Category = DataCategory.Contact, Sensitivity = DataSensitivity.Medium)]
        public string Email { get; set; } = string.Empty;

        [SensitiveData(Category = SensitiveDataCategory.Financial, Sensitivity = DataSensitivity.High)]
        public string TaxId { get; set; } = string.Empty;
    }
}
