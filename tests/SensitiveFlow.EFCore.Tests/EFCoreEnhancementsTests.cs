using FluentAssertions;
using SensitiveFlow.EFCore.Compression;
using SensitiveFlow.EFCore.Migrations;
using SensitiveFlow.EFCore.RawSql;
using SensitiveFlow.EFCore.Replay;
using Xunit;

namespace SensitiveFlow.EFCore.Tests;

public class EFCoreEnhancementsTests
{
    // Raw SQL Audit Tests
    [Fact]
    public void RawSqlAuditOptions_DefaultValues_AreValid()
    {
        var options = new RawSqlAuditOptions();

        options.Enabled.Should().BeFalse();
        options.MaxQueryLength.Should().Be(4000);
        options.IncludeParameterValues.Should().BeFalse();
        options.IncludeExecutionPlan.Should().BeFalse();
    }

    [Fact]
    public void RawSqlAuditOptions_Validate_ThrowsOnSmallMaxQueryLength()
    {
        var options = new RawSqlAuditOptions { MaxQueryLength = 50 };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*MaxQueryLength*");
    }

    [Fact]
    public void RawSqlAuditOptions_Validate_SucceedsWithValidValue()
    {
        var options = new RawSqlAuditOptions { MaxQueryLength = 100 };

        var act = () => options.Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void RawSqlAuditOptions_ShouldExcludeQuery_MatchesPattern()
    {
        var options = new RawSqlAuditOptions
        {
            ExcludePatterns = new List<string> { "SELECT 1", "sp_helptext" }
        };

        options.ShouldExcludeQuery("SELECT 1 AS Version").Should().BeTrue();
        options.ShouldExcludeQuery("EXEC sp_helptext").Should().BeTrue();
        options.ShouldExcludeQuery("SELECT * FROM Users").Should().BeFalse();
    }

    [Fact]
    public void RawSqlAuditOptions_ShouldExcludeQuery_IsCaseInsensitive()
    {
        var options = new RawSqlAuditOptions { ExcludePatterns = new List<string> { "health_check" } };

        options.ShouldExcludeQuery("EXEC Health_Check").Should().BeTrue();
    }

    [Fact]
    public void RawSqlAuditRecord_StoresCommandDetails()
    {
        var record = new RawSqlAuditRecord
        {
            CommandText = "UPDATE Users SET Email = @email WHERE Id = @id",
            CommandType = "UPDATE",
            RowsAffected = 5,
            ExecutionDurationMs = 125,
            IsSuccessful = true
        };

        record.CommandText.Should().Contain("UPDATE");
        record.RowsAffected.Should().Be(5);
        record.ExecutionDurationMs.Should().Be(125);
        record.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void RawSqlAuditRecord_IncludesParameterValues()
    {
        var record = new RawSqlAuditRecord
        {
            CommandText = "UPDATE Users SET Email = @email WHERE Id = @id",
            Parameters = new Dictionary<string, object?> { { "@email", "test@example.com" }, { "@id", 42 } }
        };

        record.ParameterCount.Should().Be(2);
        record.Parameters["@email"].Should().Be("test@example.com");
    }

    [Fact]
    public void RawSqlAuditRecord_StoresErrorOnFailure()
    {
        var record = new RawSqlAuditRecord
        {
            CommandText = "CORRUPT SYNTAX",
            IsSuccessful = false,
            ErrorMessage = "Incorrect syntax near 'CORRUPT'",
            ExceptionDetails = "SqlException: ..."
        };

        record.IsSuccessful.Should().BeFalse();
        record.ErrorMessage.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void RawSqlAuditRecord_GetQueryHash_ReturnsConsistentHash()
    {
        var record1 = new RawSqlAuditRecord { CommandText = "SELECT * FROM Users WHERE Id = 42" };
        var record2 = new RawSqlAuditRecord { CommandText = "SELECT * FROM Users WHERE Id = 99" };

        var hash1 = record1.GetQueryHash();
        var hash2 = record2.GetQueryHash();

        hash1.Should().Be(hash2); // Hashes should match (normalized)
        hash1.Length.Should().Be(16);
    }

    // Migration Audit Tests
    [Fact]
    public void MigrationAuditOptions_DefaultValues_AreValid()
    {
        var options = new MigrationAuditOptions();

        options.LogMigrations.Should().BeTrue();
        options.CaptureSchemaChanges.Should().BeTrue();
        options.TrackDataOperations.Should().BeFalse();
    }

    [Fact]
    public void MigrationAuditOptions_Validate_AcceptsValidRegex()
    {
        var options = new MigrationAuditOptions { MigrationNamePattern = @"^\d{8}" };

        var act = () => options.Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void MigrationAuditOptions_Validate_ThrowsOnInvalidRegex()
    {
        var options = new MigrationAuditOptions { MigrationNamePattern = @"(?P<invalid>" };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*regex*");
    }

    [Fact]
    public void MigrationAuditRecord_StoresAppliedMigration()
    {
        var record = new MigrationAuditRecord
        {
            MigrationName = "20240101000000_InitialCreate",
            MigrationId = "abc123",
            IsApplied = true,
            Status = "Success",
            ExecutionDurationMs = 5000
        };

        record.MigrationName.Should().Contain("InitialCreate");
        record.IsApplied.Should().BeTrue();
        record.Status.Should().Be("Success");
    }

    [Fact]
    public void MigrationAuditRecord_TracksSchemaChanges()
    {
        var record = new MigrationAuditRecord
        {
            SchemaChanges = new List<string>
            {
                "Added column 'Email' to 'Users'",
                "Added index on 'Email'",
                "Created table 'AuditLogs'"
            }
        };

        record.ChangeCount.Should().Be(3);
        record.SchemaChanges.Should().Contain("Added column 'Email' to 'Users'");
    }

    [Fact]
    public void MigrationAuditRecord_TrackDataOperations()
    {
        var record = new MigrationAuditRecord
        {
            DataOperationDescription = "Backfilled Email with UserId@example.com",
            RowsAffected = 1250,
            AppliedBy = "migration-script"
        };

        record.RowsAffected.Should().Be(1250);
        record.DataOperationDescription.Should().Contain("Backfilled");
    }

    [Fact]
    public void MigrationAuditRecord_DefaultValuesSet()
    {
        var record = new MigrationAuditRecord();

        record.RecordId.Should().NotBeNullOrEmpty();
        record.IsReversible.Should().BeTrue();
        record.Status.Should().Be("Success");
        record.AppliedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    // Record Compression Tests
    [Fact]
    public void RecordCompressionOptions_DefaultValues_AreValid()
    {
        var options = new RecordCompressionOptions();

        options.Enabled.Should().BeFalse();
        options.AggregationWindow.Should().Be(TimeSpan.FromMinutes(1));
        options.MinChangesPerGroup.Should().Be(5);
        options.Strategy.Should().Be(CompressionStrategy.TimeBased);
    }

    [Fact]
    public void RecordCompressionOptions_Validate_ThrowsOnInvalidAggregationWindow()
    {
        var options = new RecordCompressionOptions { AggregationWindow = TimeSpan.Zero };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*AggregationWindow*");
    }

    [Fact]
    public void RecordCompressionOptions_Validate_ThrowsWhenMaxLessThanMin()
    {
        var options = new RecordCompressionOptions { MinChangesPerGroup = 10, MaxChangesPerRecord = 5 };

        var act = () => options.Validate();

        act.Should().Throw<InvalidOperationException>().WithMessage("*MaxChangesPerRecord*MinChangesPerGroup*");
    }

    [Fact]
    public void RecordCompressionOptions_Validate_SucceedsWithValidValues()
    {
        var options = new RecordCompressionOptions
        {
            AggregationWindow = TimeSpan.FromSeconds(30),
            MinChangesPerGroup = 3,
            MaxChangesPerRecord = 50
        };

        var act = () => options.Validate();

        act.Should().NotThrow();
    }

    [Fact]
    public void CompressedAuditRecord_AggregatesMultipleOperations()
    {
        var record = new CompressedAuditRecord
        {
            DataSubjectId = "user-123",
            EntityType = "User",
            ChangeCount = 15,
            Operations = new HashSet<string> { "Modify", "Modify", "Modify" },
            ModifiedFields = new HashSet<string> { "Email", "Name", "Phone", "Address" }
        };

        record.ChangeCount.Should().Be(15);
        record.OperationCount.Should().Be(1);
        record.ModifiedFields.Should().HaveCount(4);
    }

    [Fact]
    public void CompressedAuditRecord_CalculatesOperationsPerSecond()
    {
        var record = new CompressedAuditRecord
        {
            ChangeCount = 100,
            WindowStartAt = DateTime.UtcNow.AddSeconds(-10),
            WindowEndAt = DateTime.UtcNow
        };

        record.WindowDuration.Should().BeCloseTo(TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(100));
        record.OperationsPerSecond.Should().BeGreaterThan(9);
        record.OperationsPerSecond.Should().BeLessThan(11);
    }

    [Fact]
    public void CompressedAuditRecord_BuildsSummary()
    {
        var record = new CompressedAuditRecord
        {
            ChangeCount = 5,
            EntityType = "Customer",
            Operations = new HashSet<string> { "Modify", "Add" }
        };

        var summary = record.BuildSummary();

        summary.Should().Contain("5 changes");
        summary.Should().Contain("Customer");
    }

    [Fact]
    public void CompressedAuditRecord_DefaultValues()
    {
        var record = new CompressedAuditRecord();

        record.RecordId.Should().NotBeNullOrEmpty();
        record.WindowStartAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        record.WindowEndAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    // Replay Testing Tests
    [Fact]
    public void AuditReplayFixture_StoresAuditSnapshots()
    {
        var fixture = new AuditReplayFixture { ScenarioName = "User Registration" };
        fixture.AuditSnapshots.Add(new AuditSnapshot
        {
            DataSubjectId = "user-1",
            EntityType = "User",
            Operation = "Add",
            FieldName = "Email",
            RecordJson = "{\"Email\":\"test@example.com\"}"
        });

        fixture.AuditRecordCount.Should().Be(1);
    }

    [Fact]
    public void AuditReplayFixture_GetDataSubjects_ReturnDistinctSubjects()
    {
        var fixture = new AuditReplayFixture { ScenarioName = "Multi-subject" };
        fixture.AuditSnapshots.Add(new AuditSnapshot { DataSubjectId = "user-1", EntityType = "User", Operation = "Add", FieldName = "Email", RecordJson = "{}" });
        fixture.AuditSnapshots.Add(new AuditSnapshot { DataSubjectId = "user-1", EntityType = "User", Operation = "Modify", FieldName = "Name", RecordJson = "{}" });
        fixture.AuditSnapshots.Add(new AuditSnapshot { DataSubjectId = "user-2", EntityType = "User", Operation = "Add", FieldName = "Email", RecordJson = "{}" });

        var subjects = fixture.GetDataSubjects().ToList();

        subjects.Should().HaveCount(2);
        subjects.Should().Contain("user-1");
        subjects.Should().Contain("user-2");
    }

    [Fact]
    public void ReplayTestBuilder_BuildsFixture()
    {
        var fixture = new ReplayTestBuilder("User Creation")
            .WithAuditSnapshot("user-1", "User", "Add", "Email", "{\"Email\":\"test@example.com\"}")
            .WithSensitiveFlowVersion("1.0.0")
            .WithDatabaseSystem("SqlServer")
            .Build();

        fixture.ScenarioName.Should().Be("User Creation");
        fixture.AuditRecordCount.Should().Be(1);
        fixture.SensitiveFlowVersion.Should().Be("1.0.0");
    }

    [Fact]
    public void ReplayTestBuilder_WithEntitySnapshot_AddsEntityStateSnapshot()
    {
        var fixture = new ReplayTestBuilder("Entity Modification")
            .WithAuditSnapshot("user-1", "User", "Modify", "Email", "{}")
            .WithEntitySnapshot("User", "user-1", "Modified", "{\"Email\":\"new@example.com\"}", "{\"Email\":\"old@example.com\"}")
            .Build();

        fixture.EntitySnapshotCount.Should().Be(1);
        fixture.EntitySnapshots[0].State.Should().Be("Modified");
    }

    [Fact]
    public void ReplayTestBuilder_WithMetadata_StoresCustomMetadata()
    {
        var fixture = new ReplayTestBuilder("Scenario")
            .WithAuditSnapshot("user-1", "User", "Add", "Email", "{}")
            .WithMetadata("Environment", "Test")
            .WithMetadata("Priority", 1)
            .Build();

        fixture.Metadata.Should().ContainKey("Environment");
        fixture.Metadata["Environment"].Should().Be("Test");
    }

    [Fact]
    public void ReplayTestBuilder_ThrowsOnMissingScenarioName()
    {
        var builder = new ReplayTestBuilder("");
        builder.WithAuditSnapshot("user-1", "User", "Add", "Email", "{}");

        var act = () => builder.Build();

        act.Should().Throw<InvalidOperationException>().WithMessage("*ScenarioName*");
    }

    [Fact]
    public void ReplayTestBuilder_ThrowsOnMissingAuditSnapshot()
    {
        var builder = new ReplayTestBuilder("Scenario");

        var act = () => builder.Build();

        act.Should().Throw<InvalidOperationException>().WithMessage("*snapshot*");
    }

    [Fact]
    public void ReplayTestBuilder_IsValid_ReturnsTrueForValidFixture()
    {
        var builder = new ReplayTestBuilder("Scenario")
            .WithAuditSnapshot("user-1", "User", "Add", "Email", "{}");

        var isValid = builder.IsValid(out var errorMessage);

        isValid.Should().BeTrue();
        errorMessage.Should().BeNull();
    }

    [Fact]
    public void ReplayTestBuilder_IsValid_ReturnsFalseForMissingDataSubject()
    {
        var builder = new ReplayTestBuilder("Scenario");
        builder.WithAuditSnapshot("", "User", "Add", "Email", "{}");

        var isValid = builder.IsValid(out var errorMessage);

        isValid.Should().BeFalse();
        errorMessage.Should().Contain("DataSubjectId");
    }

    [Fact]
    public void AuditSnapshot_StoresAuditDetails()
    {
        var snapshot = new AuditSnapshot
        {
            DataSubjectId = "user-123",
            EntityType = "User",
            Operation = "Modify",
            FieldName = "Email",
            RecordJson = "{\"Email\":\"new@example.com\"}",
            ActorId = "admin-user"
        };

        snapshot.DataSubjectId.Should().Be("user-123");
        snapshot.ActorId.Should().Be("admin-user");
        snapshot.RecordedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void EntitySnapshot_StoresEntityState()
    {
        var snapshot = new EntitySnapshot
        {
            EntityType = "User",
            EntityId = "user-1",
            State = "Modified",
            CurrentValuesJson = "{\"Email\":\"new@example.com\",\"Name\":\"John\"}",
            OriginalValuesJson = "{\"Email\":\"old@example.com\",\"Name\":\"John\"}"
        };

        snapshot.EntityId.Should().Be("user-1");
        snapshot.State.Should().Be("Modified");
        snapshot.CurrentValuesJson.Should().Contain("new@example.com");
    }
}
