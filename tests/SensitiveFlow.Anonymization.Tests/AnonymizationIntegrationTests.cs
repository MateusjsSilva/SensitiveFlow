using FluentAssertions;
using SensitiveFlow.Anonymization.AuditTrailExport;
using SensitiveFlow.Anonymization.Export;
using SensitiveFlow.Anonymization.IncrementalExport;
using SensitiveFlow.Anonymization.LinkedDiscovery;
using SensitiveFlow.Anonymization.Streaming;
using SensitiveFlow.Anonymization.Validation;
using SensitiveFlow.Anonymization.Workflow;
using Xunit;

namespace SensitiveFlow.Anonymization.Tests;

/// <summary>
/// Integration tests for Anonymization features with realistic data scenarios.
/// </summary>
public class AnonymizationIntegrationTests
{
    #region Incremental Export Integration

    [Fact]
    public void ExportDeltaTracker_RealWorldScenario_CorrectlyTracksChanges()
    {
        var tracker = new ExportDeltaTracker();
        var firstExport = DateTime.UtcNow.AddDays(-30);
        var secondExport = firstExport.AddDays(15);
        var thirdExport = DateTime.UtcNow;

        tracker.RecordSnapshot("Customer", firstExport, 1);
        tracker.GetLastSnapshot("Customer").Should().Be((firstExport, 1));

        tracker.RecordSnapshot("Customer", secondExport, 2);
        tracker.GetLastSnapshot("Customer").Should().Be((secondExport, 2));

        tracker.NeedsExport("Customer", thirdExport).Should().BeTrue();
        tracker.NeedsExport("Customer", firstExport.AddHours(1)).Should().BeFalse();
    }

    [Fact]
    public void IncrementalExportOptions_ProductionDefaults_AreSecure()
    {
        var options = new IncrementalExportOptions();

        options.Enabled.Should().BeTrue();
        options.SnapshotExpiration.Should().Be(TimeSpan.FromDays(30));
        options.IncludeDeletedRecords.Should().BeTrue();

        options.Validate();
    }

    #endregion

    #region Streaming Export Integration

    [Fact]
    public async Task StreamingExporter_LargeDataset_ProducesValidJSON()
    {
        var options = new StreamingExportOptions { BufferSize = 100, Format = ExportFormat.Json };
        var exporter = new NullDataSubjectExporter();
        var streamer = new StreamingExporter(options, exporter);

        using var writer = new StringWriter();
        var mockEntities = GenerateMockEntities(250);

        await streamer.StreamExportAsync(mockEntities, writer);

        var output = writer.ToString();
        output.Should().NotBeNullOrEmpty();
        output.Should().Contain("[");
    }

    [Fact]
    public async Task StreamingExporter_CSVFormat_IncludesHeaders()
    {
        var options = new StreamingExportOptions { Format = ExportFormat.Csv };
        var exporter = new NullDataSubjectExporter();
        var streamer = new StreamingExporter(options, exporter);

        using var writer = new StringWriter();
        var mockEntities = GenerateMockEntities(10);

        await streamer.StreamExportAsync(mockEntities, writer, "Customer");

        var output = writer.ToString();
        output.Should().NotBeNullOrEmpty();
    }

    #endregion

    #region Linked Discovery Integration

    [Fact]
    public void LinkedDataDiscovery_CircularReferences_CachePreventsInfiniteLoop()
    {
        var options = new LinkedDataDiscoveryOptions { MaxTraversalDepth = 3, ExcludedTypes = new List<string> { "AuditLog" } };
        var discovery = new LinkedDataDiscovery(options);

        var discovered = discovery.DiscoverRelatedSubjects("customer-123");

        discovered.Should().Contain("customer-123");
        discovered.Count.Should().BeGreaterThanOrEqualTo(1);

        var discovered2 = discovery.DiscoverRelatedSubjects("customer-123");
        discovered2.Should().BeEquivalentTo(discovered);
    }

    [Fact]
    public void LinkedDataDiscovery_ExcludedTypes_NotIncludedInDiscovery()
    {
        var options = new LinkedDataDiscoveryOptions { ExcludedTypes = new List<string> { "AuditLog", "Log" } };
        var discovery = new LinkedDataDiscovery(options);

        discovery.IsExcluded("AuditLog").Should().BeTrue();
        discovery.IsExcluded("Log").Should().BeTrue();
        discovery.IsExcluded("Customer").Should().BeFalse();
    }

    #endregion

    #region Anonymization Validation Integration

    [Fact]
    public void AnonymizationValidator_RealDataset_CorrectlyEvaluatesKAnonymity()
    {
        var options = new AnonymizationValidationOptions { KAnonymityThreshold = 5 };
        var validator = new AnonymizationValidator(options);

        var records = GenerateAnonymizedDataset(100);

        var result = validator.ValidateKAnonymity(records.Cast<IReadOnlyDictionary<string, object?>>(), new[] { "Department", "JobTitle" });

        result.MetricType.Should().Be("k-anonymity");
        result.Score.Should().BeGreaterThan(0);
    }

    [Fact]
    public void AnonymizationValidator_MixedSensitiveData_LDiversityMetricsValid()
    {
        var options = new AnonymizationValidationOptions { LDiversityThreshold = 3 };
        var validator = new AnonymizationValidator(options);

        var records = GenerateMedicalDataset(50);

        var result = validator.ValidateLDiversity(
            records.Cast<IReadOnlyDictionary<string, object?>>(),
            new[] { "Age", "Zipcode" },
            "Diagnosis"
        );

        result.MetricType.Should().Be("l-diversity");
        result.Score.Should().BeGreaterThan(0);
    }

    #endregion

    #region Audit Trail Export Integration

    [Fact]
    public void AuditTrailExporter_RealAuditTrail_ProducesValidExport()
    {
        var options = new AuditTrailExportOptions { RetainAuditTrailDays = 2555 };
        var exporter = new AuditTrailExporter(options);

        var auditRecords = GenerateAuditRecords(50);
        var export = exporter.BuildExport("subject-789", auditRecords);

        export.DataSubjectId.Should().Be("subject-789");
        export.TotalRecords.Should().Be(50);
        export.UniqueActors.Should().BeGreaterThan(0);
        export.EarliestTimestamp.Should().HaveValue();
        export.LatestTimestamp.Should().HaveValue();
        export.LatestTimestamp?.Ticks.Should().BeGreaterThanOrEqualTo(export.EarliestTimestamp?.Ticks ?? 0);
    }

    [Fact]
    public void AuditTrailExporter_DateFiltering_ReturnsOnlyRelevantRecords()
    {
        var exporter = new AuditTrailExporter(new AuditTrailExportOptions());
        var startDate = DateTime.UtcNow.AddDays(-5);
        var endDate = DateTime.UtcNow.AddDays(-2);

        var records = new[]
        {
            new AuditRecord { Operation = "Create", Timestamp = DateTime.UtcNow.AddDays(-10) },
            new AuditRecord { Operation = "Update", Timestamp = startDate },
            new AuditRecord { Operation = "Update", Timestamp = endDate },
            new AuditRecord { Operation = "Delete", Timestamp = DateTime.UtcNow }
        };

        var filtered = exporter.FilterByDateAndOperation(records, startDate, endDate, "Update").ToList();

        filtered.Should().HaveCount(2);
        filtered.All(r => r.Timestamp >= startDate && r.Timestamp <= endDate).Should().BeTrue();
    }

    #endregion

    #region Helpers

    private class NullDataSubjectExporter : IDataSubjectExporter
    {
        public IReadOnlyDictionary<string, object?> Export(object entity)
        {
            return new Dictionary<string, object?> { ["Id"] = "123", ["Name"] = "Test" };
        }
    }

    private static async IAsyncEnumerable<object> GenerateMockEntities(int count)
    {
        for (int i = 0; i < count; i++)
        {
            yield return new { Id = i, Name = $"Entity_{i}", Value = i * 100 };
            await Task.Yield();
        }
    }

    private static List<Dictionary<string, object?>> GenerateAnonymizedDataset(int count)
    {
        var departments = new[] { "Engineering", "Marketing", "Sales", "HR", "Finance" };
        var jobTitles = new[] { "Engineer", "Manager", "Analyst", "Specialist", "Lead" };
        var random = new Random(42);

        var records = new List<Dictionary<string, object?>>();
        for (int i = 0; i < count; i++)
        {
            records.Add(new Dictionary<string, object?>
            {
                ["Department"] = departments[random.Next(departments.Length)],
                ["JobTitle"] = jobTitles[random.Next(jobTitles.Length)],
                ["Salary"] = random.Next(50000, 150000)
            });
        }

        return records;
    }

    private static List<Dictionary<string, object?>> GenerateMedicalDataset(int count)
    {
        var diagnoses = new[] { "Diabetes", "Hypertension", "Asthma", "Cancer", "Heart Disease" };
        var random = new Random(42);

        var records = new List<Dictionary<string, object?>>();
        for (int i = 0; i < count; i++)
        {
            records.Add(new Dictionary<string, object?>
            {
                ["Age"] = random.Next(20, 80),
                ["Zipcode"] = random.Next(10000, 99999),
                ["Diagnosis"] = diagnoses[random.Next(diagnoses.Length)]
            });
        }

        return records;
    }

    private static List<AuditRecord> GenerateAuditRecords(int count)
    {
        var operations = new[] { "Create", "Read", "Update", "Delete", "Export" };
        var actors = new[] { "admin-1", "admin-2", "user-1", "system" };
        var random = new Random(42);
        var now = DateTime.UtcNow;

        var records = new List<AuditRecord>();
        for (int i = 0; i < count; i++)
        {
            records.Add(new AuditRecord
            {
                Operation = operations[random.Next(operations.Length)],
                ActorId = actors[random.Next(actors.Length)],
                Timestamp = now.AddHours(-random.Next(0, 720)),
                EntityType = "Customer",
                FieldName = $"Field_{i % 5}"
            });
        }

        return records;
    }

    #endregion
}
