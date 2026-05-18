using FluentAssertions;
using SensitiveFlow.Audit.EFCore.Alerts;
using SensitiveFlow.Audit.EFCore.Compression;
using SensitiveFlow.Audit.EFCore.Encryption;
using SensitiveFlow.Audit.EFCore.QueryBuilder;
using SensitiveFlow.Audit.EFCore.Replication;
using SensitiveFlow.Audit.EFCore.Snapshots;
using Xunit;

namespace SensitiveFlow.Audit.EFCore.Tests;

public class EFCoreEnhancementsTests
{
    #region Immutable Snapshots Tests

    [Fact]
    public void ImmutableSnapshot_DefaultConstructor_GeneratesSnapshotId()
    {
        var snapshot = new ImmutableSnapshot { DataSubjectId = "subject-123", SnapshotData = "{}" };

        snapshot.SnapshotId.Should().NotBeNullOrEmpty();
        snapshot.SnapshotId.Length.Should().Be(32);
    }

    [Fact]
    public void ImmutableSnapshot_CreatedAt_DefaultsToUtcNow()
    {
        var before = DateTime.UtcNow;
        var snapshot = new ImmutableSnapshot { DataSubjectId = "subject-123", SnapshotData = "{}" };
        var after = DateTime.UtcNow;

        snapshot.CreatedAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }

    [Fact]
    public void ImmutableSnapshot_ComputeContentHash_ProducesConsistentHash()
    {
        var snapshot = new ImmutableSnapshot { DataSubjectId = "subject-123", SnapshotData = "test-data" };

        var hash1 = snapshot.ComputeContentHash();
        var hash2 = snapshot.ComputeContentHash();

        hash1.Should().Be(hash2);
        hash1.Length.Should().Be(64);
    }

    [Fact]
    public void ImmutableSnapshot_ComputeContentHash_DifferentDataProducesDifferentHash()
    {
        var snapshot1 = new ImmutableSnapshot { DataSubjectId = "subject-123", SnapshotData = "data1" };
        var snapshot2 = new ImmutableSnapshot { DataSubjectId = "subject-123", SnapshotData = "data2" };

        snapshot1.ComputeContentHash().Should().NotBe(snapshot2.ComputeContentHash());
    }

    [Fact]
    public void ImmutableSnapshot_VerifyIntegrity_ReturnsFalseWhenHashMissing()
    {
        var snapshot = new ImmutableSnapshot { DataSubjectId = "subject-123", SnapshotData = "data", ContentHash = null };

        snapshot.VerifyIntegrity().Should().BeFalse();
    }

    [Fact]
    public void ImmutableSnapshot_VerifyIntegrity_ReturnsTrueWhenHashMatches()
    {
        var snapshot = new ImmutableSnapshot { DataSubjectId = "subject-123", SnapshotData = "data" };
        snapshot.ContentHash = snapshot.ComputeContentHash();

        snapshot.VerifyIntegrity().Should().BeTrue();
        snapshot.IsVerified.Should().BeTrue();
        snapshot.VerifiedAt.Should().HaveValue();
    }

    [Fact]
    public void ImmutableSnapshot_VerifyIntegrity_ReturnsFalseWhenHashMismatches()
    {
        var snapshot = new ImmutableSnapshot { DataSubjectId = "subject-123", SnapshotData = "data", ContentHash = "wrong-hash" };

        snapshot.VerifyIntegrity().Should().BeFalse();
        snapshot.IsVerified.Should().BeFalse();
    }

    [Fact]
    public void SnapshotOptions_Defaults_AreReasonable()
    {
        var options = new SnapshotOptions();

        options.Enabled.Should().BeTrue();
        options.SnapshotIntervalRecords.Should().Be(1000);
        options.SnapshotIntervalTime.Should().Be(TimeSpan.FromHours(24));
        options.ComputeContentHash.Should().BeTrue();
        options.CompressionAlgorithm.Should().Be("GZip");
        options.VerifyOnRead.Should().BeTrue();
    }

    [Fact]
    public void SnapshotOptions_Validate_ThrowsOnInvalidRecordInterval()
    {
        var options = new SnapshotOptions { SnapshotIntervalRecords = 0 };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SnapshotOptions_Validate_ThrowsOnInvalidTimeInterval()
    {
        var options = new SnapshotOptions { SnapshotIntervalTime = TimeSpan.Zero };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SnapshotOptions_Validate_ThrowsOnInvalidAlgorithm()
    {
        var options = new SnapshotOptions { CompressionAlgorithm = "InvalidAlgo" };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    #endregion

    #region Encryption Tests

    [Fact]
    public void EncryptedAuditRecord_IsEncrypted_ReturnsTrueWhenEncrypted()
    {
        var record = new EncryptedAuditRecord
        {
            EncryptedDetails = "ciphertext",
            EncryptionKeyVersion = 1
        };

        record.IsEncrypted().Should().BeTrue();
    }

    [Fact]
    public void EncryptedAuditRecord_IsEncrypted_ReturnsFalseWhenNotEncrypted()
    {
        var record = new EncryptedAuditRecord { EncryptedDetails = null, EncryptionKeyVersion = 0 };

        record.IsEncrypted().Should().BeFalse();
    }

    [Fact]
    public void EncryptionOptions_Defaults_AreReasonable()
    {
        var options = new EncryptionOptions();

        options.Enabled.Should().BeFalse();
        options.Algorithm.Should().Be("AES-256-GCM");
        options.KeyProvider.Should().Be("Local");
        options.EncryptFieldNames.Should().BeFalse();
        options.BatchSize.Should().Be(1000);
        options.EnableKeyRotation.Should().BeTrue();
        options.KeyRotationInterval.Should().Be(TimeSpan.FromDays(90));
    }

    [Fact]
    public void EncryptionOptions_Validate_ThrowsOnInvalidAlgorithm()
    {
        var options = new EncryptionOptions { Algorithm = "InvalidAlgo" };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void EncryptionOptions_Validate_ThrowsOnInvalidKeyProvider()
    {
        var options = new EncryptionOptions { KeyProvider = "InvalidProvider" };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void EncryptionOptions_Validate_ThrowsOnInvalidBatchSize()
    {
        var options = new EncryptionOptions { BatchSize = 0 };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    #endregion

    #region Query Builder Tests

    [Fact]
    public void AuditQueryBuilder_ByDataSubject_SetsCriteria()
    {
        var builder = new AuditQueryBuilder();

        var result = builder.ByDataSubject("subject-123").Build();

        result.DataSubjectId.Should().Be("subject-123");
    }

    [Fact]
    public void AuditQueryBuilder_ByDateRange_SetsDates()
    {
        var builder = new AuditQueryBuilder();
        var start = DateTime.UtcNow.AddDays(-10);
        var end = DateTime.UtcNow;

        var result = builder.ByDateRange(start, end).Build();

        result.StartDate.Should().Be(start);
        result.EndDate.Should().Be(end);
    }

    [Fact]
    public void AuditQueryBuilder_ByDateRange_ThrowsWhenEndBeforeStart()
    {
        var builder = new AuditQueryBuilder();
        var start = DateTime.UtcNow;
        var end = start.AddDays(-1);

        var act = () => builder.ByDateRange(start, end);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AuditQueryBuilder_ByEntity_SetsCriteria()
    {
        var builder = new AuditQueryBuilder();

        var result = builder.ByEntity("Customer").Build();

        result.Entity.Should().Be("Customer");
    }

    [Fact]
    public void AuditQueryBuilder_ByOperation_SetsCriteria()
    {
        var builder = new AuditQueryBuilder();

        var result = builder.ByOperation("Delete").Build();

        result.Operation.Should().Be("Delete");
    }

    [Fact]
    public void AuditQueryBuilder_ByActor_SetsCriteria()
    {
        var builder = new AuditQueryBuilder();

        var result = builder.ByActor("admin-456").Build();

        result.ActorId.Should().Be("admin-456");
    }

    [Fact]
    public void AuditQueryBuilder_WithPagination_SetsPaging()
    {
        var builder = new AuditQueryBuilder();

        var result = builder.WithPagination(5, 50).Build();

        result.PageNumber.Should().Be(5);
        result.PageSize.Should().Be(50);
    }

    [Fact]
    public void AuditQueryBuilder_WithPagination_ThrowsOnNegativePageNumber()
    {
        var builder = new AuditQueryBuilder();

        var act = () => builder.WithPagination(-1, 50);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AuditQueryBuilder_WithPagination_ThrowsOnInvalidPageSize()
    {
        var builder = new AuditQueryBuilder();

        var act = () => builder.WithPagination(0, 0);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AuditQueryBuilder_OrderBy_SetsSorting()
    {
        var builder = new AuditQueryBuilder();

        var result = builder.OrderBy("DataSubjectId", false).Build();

        result.OrderBy.Should().Be("DataSubjectId");
        result.IsDescending.Should().BeFalse();
    }

    [Fact]
    public void AuditQueryBuilder_Fluent_ChainsMultipleCriteria()
    {
        var builder = new AuditQueryBuilder();
        var start = DateTime.UtcNow.AddDays(-5);
        var end = DateTime.UtcNow;

        var result = builder
            .ByDataSubject("subject-123")
            .ByEntity("Order")
            .ByOperation("Delete")
            .ByDateRange(start, end)
            .WithPagination(0, 100)
            .Build();

        result.DataSubjectId.Should().Be("subject-123");
        result.Entity.Should().Be("Order");
        result.Operation.Should().Be("Delete");
        result.PageSize.Should().Be(100);
    }

    #endregion

    #region Real-Time Alerts Tests

    [Fact]
    public void RealTimeAlertPolicy_Defaults_AreReasonable()
    {
        var policy = new RealTimeAlertPolicy { Name = "TestAlert" };

        policy.PatternType.Should().Be(AlertPatternType.BulkDelete);
        policy.Threshold.Should().Be(10);
        policy.TimeWindow.Should().Be(TimeSpan.FromMinutes(1));
        policy.Severity.Should().Be(AlertSeverity.Warning);
        policy.Enabled.Should().BeTrue();
    }

    [Fact]
    public void RealTimeAlertPolicy_Validate_ThrowsWhenNameEmpty()
    {
        var policy = new RealTimeAlertPolicy { Name = "" };

        var act = () => policy.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RealTimeAlertPolicy_Validate_ThrowsOnInvalidThreshold()
    {
        var policy = new RealTimeAlertPolicy { Name = "Test", Threshold = 0 };

        var act = () => policy.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RealTimeAlertPolicy_Validate_ThrowsOnInvalidTimeWindow()
    {
        var policy = new RealTimeAlertPolicy { Name = "Test", TimeWindow = TimeSpan.Zero };

        var act = () => policy.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AlertEvent_DefaultsToUtcNow()
    {
        var before = DateTime.UtcNow;
        var alert = new AlertEvent { PolicyId = "pol-1", AlertName = "Test", Message = "Alert" };
        var after = DateTime.UtcNow;

        alert.TriggeredAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }

    [Fact]
    public void AlertEvent_TracksSeverityAndChannels()
    {
        var alert = new AlertEvent
        {
            PolicyId = "pol-1",
            AlertName = "BulkDelete",
            Message = "10 deletes detected",
            Severity = AlertSeverity.Critical,
            NotifiedChannels = new List<string> { "Email", "Webhook" }
        };

        alert.Severity.Should().Be(AlertSeverity.Critical);
        alert.NotifiedChannels.Should().Contain("Email");
    }

    [Fact]
    public void AlertEvent_AcknowledgmentTracking()
    {
        var alert = new AlertEvent { PolicyId = "pol-1", AlertName = "Test", Message = "Alert" };

        alert.IsAcknowledged.Should().BeFalse();

        alert.IsAcknowledged = true;
        alert.AcknowledgedAt = DateTime.UtcNow;
        alert.AcknowledgedBy = "admin@example.com";

        alert.IsAcknowledged.Should().BeTrue();
        alert.AcknowledgedBy.Should().Be("admin@example.com");
    }

    #endregion

    #region Compression Tests

    [Fact]
    public void CompressionOptions_Defaults_AreReasonable()
    {
        var options = new CompressionOptions();

        options.Enabled.Should().BeTrue();
        options.Algorithm.Should().Be("GZip");
        options.CompressAfterDays.Should().Be(30);
        options.BatchSize.Should().Be(10000);
        options.MaxUncompressedMb.Should().Be(100);
    }

    [Fact]
    public void CompressionOptions_Validate_ThrowsOnInvalidAlgorithm()
    {
        var options = new CompressionOptions { Algorithm = "Invalid" };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AuditRecordCompression_ConstructorThrowsOnNullOptions()
    {
        var act = () => new AuditRecordCompression(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AuditRecordCompression_Compress_ReducesDataSize()
    {
        var options = new CompressionOptions { Algorithm = "GZip" };
        var compressor = new AuditRecordCompression(options);

        var largeData = string.Concat(Enumerable.Repeat("This is test audit data. ", 1000));
        var compressed = compressor.Compress(largeData);

        compressed.CompressedSizeBytes.Should().BeLessThan(compressed.OriginalSizeBytes);
        compressed.CompressionRatio.Should().BeGreaterThan(0);
        compressed.GetBytesSaved().Should().BeGreaterThan(0);
    }

    [Fact]
    public void AuditRecordCompression_Compress_ThrowsOnNullData()
    {
        var options = new CompressionOptions();
        var compressor = new AuditRecordCompression(options);

        var act = () => compressor.Compress(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AuditRecordCompression_Decompress_RestoresOriginalData()
    {
        var options = new CompressionOptions { Algorithm = "GZip" };
        var compressor = new AuditRecordCompression(options);

        var originalData = "{\"records\":[{\"id\":1,\"data\":\"test\"}]}";
        var compressed = compressor.Compress(originalData);
        var decompressed = compressor.Decompress(compressed);

        decompressed.Should().Be(originalData);
    }

    [Fact]
    public void CompressedAuditBatch_GetBytesSaved_CalculatesCorrectly()
    {
        var batch = new CompressedAuditBatch { OriginalSizeBytes = 1000, CompressedSizeBytes = 350 };

        batch.GetBytesSaved().Should().Be(650);
    }

    [Fact]
    public void CompressedAuditBatch_GetCompressionRatioDecimal_CalculatesCorrectly()
    {
        var batch = new CompressedAuditBatch { CompressionRatio = 65.0 };

        batch.GetCompressionRatioDecimal().Should().Be(0.65);
    }

    #endregion

    #region Replication Tests

    [Fact]
    public void ReplicationOptions_Defaults_AreReasonable()
    {
        var options = new ReplicationOptions();

        options.Enabled.Should().BeFalse();
        options.Strategy.Should().Be(ReplicationStrategy.EventualConsistency);
        options.BatchSize.Should().Be(100);
        options.ReplicationTimeout.Should().Be(TimeSpan.FromSeconds(5));
        options.MaxRetries.Should().Be(5);
        options.VerifyConsistency.Should().BeTrue();
    }

    [Fact]
    public void ReplicationOptions_Validate_ThrowsWhenNoReplicas()
    {
        var options = new ReplicationOptions { ReplicaConnectionStrings = new List<string>() };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ReplicationOptions_Validate_ThrowsOnEmptyConnectionString()
    {
        var options = new ReplicationOptions { ReplicaConnectionStrings = new List<string> { "" } };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ReplicationOptions_Validate_ThrowsOnInvalidBatchSize()
    {
        var options = new ReplicationOptions
        {
            ReplicaConnectionStrings = new List<string> { "Server=replica1;..." },
            BatchSize = 0
        };

        var act = () => options.Validate();

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ReplicationStatus_DefaultsToNow()
    {
        var before = DateTime.UtcNow;
        var status = new ReplicationStatus { ReplicaId = "replica-1" };
        var after = DateTime.UtcNow;

        status.AttemptedAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }

    [Fact]
    public void ReplicationStatus_TracksRetries()
    {
        var status = new ReplicationStatus { ReplicaId = "replica-1" };

        status.RetryCount.Should().Be(0);

        status.RetryCount = 3;

        status.RetryCount.Should().Be(3);
    }

    #endregion
}
