using FluentAssertions;
using SensitiveFlow.Audit.EFCore.Alerts;
using SensitiveFlow.Audit.EFCore.Compression;
using SensitiveFlow.Audit.EFCore.Encryption;
using SensitiveFlow.Audit.EFCore.QueryBuilder;
using SensitiveFlow.Audit.EFCore.Replication;
using SensitiveFlow.Audit.EFCore.Snapshots;
using Xunit;

namespace SensitiveFlow.Audit.EFCore.Tests;

/// <summary>
/// Integration tests for EFCore audit features with production scenarios.
/// </summary>
public class EFCoreIntegrationTests
{
    #region Snapshot Integration

    [Fact]
    public void ImmutableSnapshot_ContentHashVerification_ProductionScenario()
    {
        var largeJsonData = GenerateLargeAuditJSON(1000);
        var snapshot = new ImmutableSnapshot
        {
            DataSubjectId = "subject-prod-001",
            SnapshotData = largeJsonData,
            RecordCount = 1000
        };

        snapshot.ContentHash = snapshot.ComputeContentHash();
        var isValid = snapshot.VerifyIntegrity();

        isValid.Should().BeTrue();
        snapshot.IsVerified.Should().BeTrue();
        snapshot.VerifiedAt.Should().HaveValue();
    }

    [Fact]
    public void SnapshotOptions_ProductionDefaults_BalanceFrequencyAndStorage()
    {
        var options = new SnapshotOptions();

        options.Enabled.Should().BeTrue();
        options.SnapshotIntervalRecords.Should().Be(1000);
        options.SnapshotIntervalTime.Should().Be(TimeSpan.FromHours(24));
        options.ComputeContentHash.Should().BeTrue();
        options.CompressionAlgorithm.Should().Be("GZip");

        options.Validate();
    }

    #endregion

    #region Encryption Integration

    [Fact]
    public void EncryptionOptions_MultiAlgorithmSupport_ValidatesCorrectly()
    {
        var algorithms = new[] { "AES-256-GCM", "AES-256-CBC", "ChaCha20-Poly1305" };

        foreach (var algo in algorithms)
        {
            var options = new EncryptionOptions { Algorithm = algo, Enabled = true };
            options.Validate();
        }
    }

    [Fact]
    public void EncryptionOptions_KeyRotationPolicy_EnforcesSecurityBoundaries()
    {
        var options = new EncryptionOptions
        {
            Enabled = true,
            EnableKeyRotation = true,
            KeyRotationInterval = TimeSpan.FromDays(90),
            BatchSize = 10000
        };

        options.Validate();
        options.KeyRotationInterval.Days.Should().Be(90);
    }

    #endregion

    #region Query Builder Integration

    [Fact]
    public void AuditQueryBuilder_ComplexQuery_FullFilterChain()
    {
        var start = DateTime.UtcNow.AddDays(-30);
        var end = DateTime.UtcNow;

        var query = new AuditQueryBuilder()
            .ByDataSubject("customer-prod-123")
            .ByEntity("Order")
            .ByOperation("Delete")
            .ByActor("admin-user-456")
            .ByDateRange(start, end)
            .WithPagination(0, 100)
            .OrderBy("Timestamp", descending: true)
            .Build();

        query.DataSubjectId.Should().Be("customer-prod-123");
        query.Entity.Should().Be("Order");
        query.Operation.Should().Be("Delete");
        query.ActorId.Should().Be("admin-user-456");
        query.StartDate.Should().Be(start);
        query.EndDate.Should().Be(end);
        query.PageSize.Should().Be(100);
        query.IsDescending.Should().BeTrue();
    }

    [Fact]
    public void AuditQueryBuilder_PaginationBoundaries_HandlesCorrectly()
    {
        var query1 = new AuditQueryBuilder().WithPagination(0, 50).Build();
        var query2 = new AuditQueryBuilder().WithPagination(100, 1000).Build();

        query1.PageNumber.Should().Be(0);
        query1.PageSize.Should().Be(50);

        query2.PageNumber.Should().Be(100);
        query2.PageSize.Should().Be(1000);
    }

    #endregion

    #region Real-Time Alerts Integration

    [Fact]
    public void RealTimeAlertPolicy_BulkDeletePattern_ProductionConfiguration()
    {
        var policy = new RealTimeAlertPolicy
        {
            Name = "BulkDeleteDetector",
            PatternType = AlertPatternType.BulkDelete,
            Threshold = 50,
            TimeWindow = TimeSpan.FromMinutes(5),
            Severity = AlertSeverity.Critical,
            NotificationChannels = new List<string> { "Email", "Webhook", "PagerDuty" }
        };

        policy.Validate();
        policy.Enabled.Should().BeTrue();
    }

    [Fact]
    public void AlertEvent_FullLifecycle_FromTriggeredToAcknowledged()
    {
        var alert = new AlertEvent
        {
            PolicyId = "pol-bulk-delete-001",
            AlertName = "Bulk Delete Detected",
            Message = "50 records deleted in 5 minutes",
            Severity = AlertSeverity.Critical,
            AffectedSubjects = new List<string> { "subject-123", "subject-456" },
            ActualValue = 50,
            ThresholdValue = 50
        };

        alert.IsAcknowledged.Should().BeFalse();

        alert.IsAcknowledged = true;
        alert.AcknowledgedBy = "security-team@company.com";
        alert.AcknowledgedAt = DateTime.UtcNow;

        alert.IsAcknowledged.Should().BeTrue();
        alert.AcknowledgedBy.Should().NotBeNullOrEmpty();
    }

    #endregion

    #region Compression Integration

    [Fact]
    public void AuditRecordCompression_MultiAlgorithm_CompressionRatios()
    {
        var largeData = GenerateLargeAuditJSON(10000);

        var algorithms = new[] { "GZip", "Deflate", "Brotli" };
        var compressionResults = new Dictionary<string, double>();

        foreach (var algo in algorithms)
        {
            var compressor = new AuditRecordCompression(new CompressionOptions { Algorithm = algo });
            var result = compressor.Compress(largeData);

            compressionResults[algo] = result.CompressionRatio;
            result.CompressionRatio.Should().BeGreaterThan(0);
            result.OriginalSizeBytes.Should().BeGreaterThan(result.CompressedSizeBytes);
        }

        compressionResults.Values.Should().AllSatisfy(ratio => ratio.Should().BeGreaterThan(0));
    }

    [Fact]
    public void AuditRecordCompression_DecompressRoundTrip_DataIntegrity()
    {
        var original = GenerateLargeAuditJSON(5000);
        var compressor = new AuditRecordCompression(new CompressionOptions { Algorithm = "GZip" });

        var compressed = compressor.Compress(original);
        var decompressed = compressor.Decompress(compressed);

        decompressed.Should().Be(original);
    }

    #endregion

    #region Replication Integration

    [Fact]
    public void ReplicationOptions_MultiRegion_HighAvailabilitySetup()
    {
        var options = new ReplicationOptions
        {
            Enabled = true,
            Strategy = ReplicationStrategy.EventualConsistency,
            ReplicaConnectionStrings = new List<string>
            {
                "Server=replica1.eastus.azure.com;Database=audit",
                "Server=replica2.westus.azure.com;Database=audit",
                "Server=replica3.euwest.azure.com;Database=audit"
            },
            BatchSize = 500,
            MaxRetries = 5,
            VerifyConsistency = true
        };

        options.Validate();
        options.ReplicaConnectionStrings.Should().HaveCount(3);
    }

    [Fact]
    public void ReplicationStatus_RetryTracking_ProducesAuditTrail()
    {
        var status = new ReplicationStatus { ReplicaId = "replica-1" };

        status.IsSuccessful = false;
        status.RetryCount = 0;
        status.ErrorMessage = "Connection timeout";

        status.RetryCount = 1;
        status.IsSuccessful = false;

        status.RetryCount = 2;
        status.IsSuccessful = true;
        status.RecordsReplicated = 1000;

        status.RetryCount.Should().Be(2);
        status.IsSuccessful.Should().BeTrue();
    }

    #endregion

    #region Helpers

    private static string GenerateLargeAuditJSON(int recordCount)
    {
        var records = new System.Collections.Generic.List<object>();
        for (int i = 0; i < recordCount; i++)
        {
            records.Add(new
            {
                Id = i,
                DataSubjectId = $"subject-{i % 100}",
                Entity = "Customer",
                Field = $"Field_{i % 10}",
                Operation = "Update",
                Timestamp = DateTime.UtcNow.AddHours(-i),
                ActorId = $"admin-{i % 5}",
                Details = $"Changed value from old_{i} to new_{i}"
            });
        }

        return System.Text.Json.JsonSerializer.Serialize(records);
    }

    #endregion
}
