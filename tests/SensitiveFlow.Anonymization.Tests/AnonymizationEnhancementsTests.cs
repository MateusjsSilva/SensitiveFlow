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

public class AnonymizationEnhancementsTests
{
    #region Incremental Export Tests

    [Fact]
    public void ExportDeltaTracker_RecordSnapshot_TracksTimestampAndVersion()
    {
        var tracker = new ExportDeltaTracker();
        var now = DateTime.UtcNow;

        tracker.RecordSnapshot("Customer", now, 1);

        tracker.GetLastSnapshot("Customer").Should().Be((now, 1));
    }

    [Fact]
    public void ExportDeltaTracker_GetLastSnapshot_ReturnsNullForUnknownType()
    {
        var tracker = new ExportDeltaTracker();

        tracker.GetLastSnapshot("Unknown").Should().BeNull();
    }

    [Fact]
    public void ExportDeltaTracker_NeedsExport_ReturnsTrueForUnexportedType()
    {
        var tracker = new ExportDeltaTracker();

        tracker.NeedsExport("Customer", DateTime.UtcNow).Should().BeTrue();
    }

    [Fact]
    public void ExportDeltaTracker_NeedsExport_ReturnsTrueForModifiedData()
    {
        var tracker = new ExportDeltaTracker();
        var oldTime = DateTime.UtcNow.AddDays(-1);

        tracker.RecordSnapshot("Customer", oldTime, 1);
        var needsExport = tracker.NeedsExport("Customer", DateTime.UtcNow);

        needsExport.Should().BeTrue();
    }

    [Fact]
    public void ExportDeltaTracker_NeedsExport_ReturnsFalseForUnchangedData()
    {
        var tracker = new ExportDeltaTracker();
        var timestamp = DateTime.UtcNow;

        tracker.RecordSnapshot("Customer", timestamp, 1);
        var needsExport = tracker.NeedsExport("Customer", timestamp.AddHours(-1));

        needsExport.Should().BeFalse();
    }

    [Fact]
    public void ExportDeltaTracker_Clear_RemovesAllSnapshots()
    {
        var tracker = new ExportDeltaTracker();
        tracker.RecordSnapshot("Customer", DateTime.UtcNow, 1);
        tracker.RecordSnapshot("Order", DateTime.UtcNow, 1);

        tracker.Clear();

        tracker.GetLastSnapshot("Customer").Should().BeNull();
        tracker.GetLastSnapshot("Order").Should().BeNull();
    }

    [Fact]
    public void IncrementalExportOptions_Validate_ThrowsOnInvalidExpiration()
    {
        var options = new IncrementalExportOptions { SnapshotExpiration = TimeSpan.Zero };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void IncrementalExportOptions_Defaults_AreReasonable()
    {
        var options = new IncrementalExportOptions();

        options.Enabled.Should().BeTrue();
        options.SnapshotExpiration.Should().Be(TimeSpan.FromDays(30));
        options.IncludeDeletedRecords.Should().BeTrue();
    }

    #endregion

    #region Streaming Export Tests

    [Fact]
    public void StreamingExportOptions_Validate_ThrowsOnInvalidBufferSize()
    {
        var options = new StreamingExportOptions { BufferSize = 0 };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void StreamingExportOptions_Validate_ThrowsOnInvalidMemory()
    {
        var options = new StreamingExportOptions { MaxMemoryMb = -1 };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void StreamingExportOptions_Defaults_AreReasonable()
    {
        var options = new StreamingExportOptions();

        options.Enabled.Should().BeTrue();
        options.BufferSize.Should().Be(1000);
        options.MaxMemoryMb.Should().Be(50);
        options.Format.Should().Be(ExportFormat.Json);
    }

    [Fact]
    public void StreamingExporter_ConstructorThrowsOnNullOptions()
    {
        var exporter = new NullDataSubjectExporter();

        var act = () => new StreamingExporter(null!, exporter);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void StreamingExporter_ConstructorThrowsOnNullExporter()
    {
        var options = new StreamingExportOptions();

        var act = () => new StreamingExporter(options, null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task StreamingExporter_StreamExportAsync_ThrowsOnNullEntities()
    {
        var exporter = new NullDataSubjectExporter();
        var streamer = new StreamingExporter(new StreamingExportOptions(), exporter);

        var act = async () =>
        {
            using var writer = new StringWriter();
            await streamer.StreamExportAsync(null!, writer);
        };

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task StreamingExporter_StreamExportAsync_ThrowsOnNullWriter()
    {
        var exporter = new NullDataSubjectExporter();
        var streamer = new StreamingExporter(new StreamingExportOptions(), exporter);
        var entities = EmptyAsyncEnumerable<object>();

        var act = async () =>
        {
            await streamer.StreamExportAsync(entities, null!);
        };

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    #endregion

    #region Workflow Tests

    [Fact]
    public void ExportWorkflowOptions_Defaults_AreReasonable()
    {
        var options = new ExportWorkflowOptions();

        options.ArchiveExport.Should().BeTrue();
        options.ArchiveRetention.Should().Be(TimeSpan.FromDays(365 * 7));
        options.DeliveryTimeout.Should().Be(TimeSpan.FromSeconds(30));
        options.EncryptExport.Should().BeTrue();
    }

    [Fact]
    public void ExportWorkflowOptions_Validate_ThrowsOnInvalidRetention()
    {
        var options = new ExportWorkflowOptions { ArchiveRetention = TimeSpan.Zero };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ExportWorkflowOptions_Validate_ThrowsOnInvalidTimeout()
    {
        var options = new ExportWorkflowOptions { DeliveryTimeout = TimeSpan.FromSeconds(-1) };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ExportWorkflowResult_TracksDeliveryChannels()
    {
        var result = new ExportWorkflowResult
        {
            DataSubjectId = "user-123",
            DeliveryChannels = new List<string> { "email", "portal" }
        };

        result.DeliveryChannels.Should().HaveCount(2);
        result.DeliveryChannels.Should().Contain("email");
    }

    [Fact]
    public void ExportWorkflowResult_DefaultsToUtcNow()
    {
        var before = DateTime.UtcNow;
        var result = new ExportWorkflowResult { DataSubjectId = "test" };
        var after = DateTime.UtcNow;

        result.ExportedAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }

    #endregion

    #region Linked Discovery Tests

    [Fact]
    public void LinkedDataDiscoveryOptions_Defaults_AreReasonable()
    {
        var options = new LinkedDataDiscoveryOptions();

        options.Enabled.Should().BeTrue();
        options.MaxTraversalDepth.Should().Be(3);
        options.IncludeReverseNavigations.Should().BeTrue();
        options.MaxRecordsPerLink.Should().Be(10000);
    }

    [Fact]
    public void LinkedDataDiscoveryOptions_Validate_ThrowsOnInvalidDepth()
    {
        var options = new LinkedDataDiscoveryOptions { MaxTraversalDepth = 0 };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void LinkedDataDiscoveryOptions_Validate_ThrowsOnInvalidRecordLimit()
    {
        var options = new LinkedDataDiscoveryOptions { MaxRecordsPerLink = -1 };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void LinkedDataDiscovery_ConstructorThrowsOnNullOptions()
    {
        var act = () => new LinkedDataDiscovery(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void LinkedDataDiscovery_DiscoverRelatedSubjects_IncludesStartingSubject()
    {
        var discovery = new LinkedDataDiscovery(new LinkedDataDiscoveryOptions());

        var result = discovery.DiscoverRelatedSubjects("subject-123");

        result.Should().Contain("subject-123");
    }

    [Fact]
    public void LinkedDataDiscovery_IsExcluded_ReturnsTrueForExcludedTypes()
    {
        var options = new LinkedDataDiscoveryOptions { ExcludedTypes = new List<string> { "AuditLog" } };
        var discovery = new LinkedDataDiscovery(options);

        discovery.IsExcluded("AuditLog").Should().BeTrue();
        discovery.IsExcluded("Customer").Should().BeFalse();
    }

    [Fact]
    public void LinkedDataDiscovery_ClearCache_ResetsVisitedState()
    {
        var discovery = new LinkedDataDiscovery(new LinkedDataDiscoveryOptions());

        discovery.DiscoverRelatedSubjects("subject-1");
        discovery.ClearCache();
        var result = discovery.DiscoverRelatedSubjects("subject-1");

        result.Should().Contain("subject-1");
    }

    #endregion

    #region Validation Tests

    [Fact]
    public void AnonymizationValidationOptions_Defaults_AreReasonable()
    {
        var options = new AnonymizationValidationOptions();

        options.KAnonymityThreshold.Should().Be(5);
        options.LDiversityThreshold.Should().Be(2);
        options.StrictMode.Should().BeTrue();
    }

    [Fact]
    public void AnonymizationValidationOptions_Validate_ThrowsOnInvalidKAnonymity()
    {
        var options = new AnonymizationValidationOptions { KAnonymityThreshold = 0 };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AnonymizationValidationOptions_Validate_ThrowsOnInvalidLDiversity()
    {
        var options = new AnonymizationValidationOptions { LDiversityThreshold = -1 };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AnonymizationValidator_ConstructorThrowsOnNullOptions()
    {
        var act = () => new AnonymizationValidator(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AnonymizationValidator_ValidateKAnonymity_FailsWhenMinimumSizeBelowThreshold()
    {
        var options = new AnonymizationValidationOptions { KAnonymityThreshold = 5 };
        var validator = new AnonymizationValidator(options);

        var records = new[]
        {
            new Dictionary<string, object?> { ["Name"] = "Alice", ["DOB"] = "1990-01-01" },
            new Dictionary<string, object?> { ["Name"] = "Alice", ["DOB"] = "1990-01-01" },
            new Dictionary<string, object?> { ["Name"] = "Bob", ["DOB"] = "1985-05-15" }
        };

        var result = validator.ValidateKAnonymity(records.Cast<IReadOnlyDictionary<string, object?>>(), new[] { "Name", "DOB" });

        result.IsValid.Should().BeFalse();
        result.Score.Should().BeLessThan(5);
    }

    [Fact]
    public void AnonymizationValidator_ValidateKAnonymity_PassesWhenMinimumSizeMetThreshold()
    {
        var options = new AnonymizationValidationOptions { KAnonymityThreshold = 2 };
        var validator = new AnonymizationValidator(options);

        var records = new[]
        {
            new Dictionary<string, object?> { ["Name"] = "Alice", ["DOB"] = "1990-01-01" },
            new Dictionary<string, object?> { ["Name"] = "Alice", ["DOB"] = "1990-01-01" },
            new Dictionary<string, object?> { ["Name"] = "Bob", ["DOB"] = "1985-05-15" },
            new Dictionary<string, object?> { ["Name"] = "Bob", ["DOB"] = "1985-05-15" }
        };

        var result = validator.ValidateKAnonymity(records.Cast<IReadOnlyDictionary<string, object?>>(), new[] { "Name", "DOB" });

        result.IsValid.Should().BeTrue();
        result.Score.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void AnonymizationValidator_ValidateLDiversity_FailsWhenInsufficientDistinctValues()
    {
        var options = new AnonymizationValidationOptions { LDiversityThreshold = 3 };
        var validator = new AnonymizationValidator(options);

        var records = new[]
        {
            new Dictionary<string, object?> { ["Name"] = "Alice", ["Disease"] = "Cancer" },
            new Dictionary<string, object?> { ["Name"] = "Alice", ["Disease"] = "Cancer" },
            new Dictionary<string, object?> { ["Name"] = "Alice", ["Disease"] = "Cancer" }
        };

        var result = validator.ValidateLDiversity(records.Cast<IReadOnlyDictionary<string, object?>>(), new[] { "Name" }, "Disease");

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void AnonymizationValidator_ValidateLDiversity_PassesWithSufficientDistinctValues()
    {
        var options = new AnonymizationValidationOptions { LDiversityThreshold = 2 };
        var validator = new AnonymizationValidator(options);

        var records = new[]
        {
            new Dictionary<string, object?> { ["Name"] = "Alice", ["Disease"] = "Cancer" },
            new Dictionary<string, object?> { ["Name"] = "Alice", ["Disease"] = "Diabetes" },
            new Dictionary<string, object?> { ["Name"] = "Bob", ["Disease"] = "Cancer" },
            new Dictionary<string, object?> { ["Name"] = "Bob", ["Disease"] = "Asthma" }
        };

        var result = validator.ValidateLDiversity(records.Cast<IReadOnlyDictionary<string, object?>>(), new[] { "Name" }, "Disease");

        result.IsValid.Should().BeTrue();
        result.Score.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public void AnonymizationValidator_ValidateKAnonymity_HandlesEmptyQuasiIdentifiers()
    {
        var validator = new AnonymizationValidator(new AnonymizationValidationOptions());
        var records = new[] { new Dictionary<string, object?> { ["Name"] = "Alice" } };

        var result = validator.ValidateKAnonymity(records.Cast<IReadOnlyDictionary<string, object?>>(), new string[0]);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void AnonymizationValidator_ValidateKAnonymity_HandlesEmptyRecords()
    {
        var validator = new AnonymizationValidator(new AnonymizationValidationOptions());

        var result = validator.ValidateKAnonymity(new Dictionary<string, object?>[0].Cast<IReadOnlyDictionary<string, object?>>(), new[] { "Name" });

        result.IsValid.Should().BeTrue();
    }

    #endregion

    #region Audit Trail Export Tests

    [Fact]
    public void AuditTrailExportOptions_Defaults_AreReasonable()
    {
        var options = new AuditTrailExportOptions();

        options.IncludeAuditDetailsInDataExport.Should().BeTrue();
        options.RetainAuditTrailDays.Should().Be(2555);
        options.IncludeActorIpAddress.Should().BeTrue();
        options.IncludeValueChanges.Should().BeTrue();
    }

    [Fact]
    public void AuditTrailExportOptions_Validate_ThrowsOnNegativeRetention()
    {
        var options = new AuditTrailExportOptions { RetainAuditTrailDays = -1 };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AuditTrailExporter_ConstructorThrowsOnNullOptions()
    {
        var act = () => new AuditTrailExporter(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AuditTrailExporter_BuildExport_TracksOperationCounts()
    {
        var options = new AuditTrailExportOptions();
        var exporter = new AuditTrailExporter(options);

        var records = new[]
        {
            new AuditRecord { Operation = "Create", ActorId = "admin-1", Timestamp = DateTime.UtcNow },
            new AuditRecord { Operation = "Update", ActorId = "admin-1", Timestamp = DateTime.UtcNow },
            new AuditRecord { Operation = "Update", ActorId = "admin-2", Timestamp = DateTime.UtcNow },
            new AuditRecord { Operation = "Delete", ActorId = "admin-2", Timestamp = DateTime.UtcNow }
        };

        var export = exporter.BuildExport("subject-123", records);

        export.TotalRecords.Should().Be(4);
        export.OperationCounts["Create"].Should().Be(1);
        export.OperationCounts["Update"].Should().Be(2);
        export.OperationCounts["Delete"].Should().Be(1);
        export.UniqueActors.Should().Be(2);
    }

    [Fact]
    public void AuditTrailExporter_BuildExport_TracksDatesCorrectly()
    {
        var options = new AuditTrailExportOptions();
        var exporter = new AuditTrailExporter(options);

        var earliest = DateTime.UtcNow.AddDays(-10);
        var latest = DateTime.UtcNow;

        var records = new[]
        {
            new AuditRecord { Operation = "Create", Timestamp = earliest },
            new AuditRecord { Operation = "Update", Timestamp = latest }
        };

        var export = exporter.BuildExport("subject-123", records);

        export.EarliestTimestamp.Should().Be(earliest);
        export.LatestTimestamp.Should().Be(latest);
    }

    [Fact]
    public void AuditTrailExporter_FilterByDateAndOperation_FiltersCorrectly()
    {
        var exporter = new AuditTrailExporter(new AuditTrailExportOptions());

        var start = DateTime.UtcNow.AddDays(-5);
        var end = DateTime.UtcNow.AddDays(-2);

        var records = new[]
        {
            new AuditRecord { Operation = "Create", Timestamp = DateTime.UtcNow.AddDays(-10) },
            new AuditRecord { Operation = "Update", Timestamp = start },
            new AuditRecord { Operation = "Update", Timestamp = end },
            new AuditRecord { Operation = "Delete", Timestamp = DateTime.UtcNow }
        };

        var filtered = exporter.FilterByDateAndOperation(records, start, end, "Update").ToList();

        filtered.Should().HaveCount(2);
        filtered.Should().AllSatisfy(r => r.Operation.Should().Be("Update"));
    }

    [Fact]
    public void AuditTrailExporter_FilterByDateAndOperation_HandlesNullOperation()
    {
        var exporter = new AuditTrailExporter(new AuditTrailExportOptions());

        var start = DateTime.UtcNow.AddDays(-5);
        var end = DateTime.UtcNow;

        var records = new[]
        {
            new AuditRecord { Operation = "Create", Timestamp = start },
            new AuditRecord { Operation = null, Timestamp = start }
        };

        var filtered = exporter.FilterByDateAndOperation(records, start, end, null).ToList();

        filtered.Should().HaveCount(2);
    }

    #endregion

    #region Helpers

    private class NullDataSubjectExporter : IDataSubjectExporter
    {
        public IReadOnlyDictionary<string, object?> Export(object entity)
        {
            return new Dictionary<string, object?>();
        }
    }

    private static async IAsyncEnumerable<T> EmptyAsyncEnumerable<T>()
    {
        await System.Threading.Tasks.Task.CompletedTask;
        yield break;
    }

    #endregion
}
