using FluentAssertions;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.TestKit;

namespace SensitiveFlow.TestKit.Tests;

public sealed class TestKitUtilitiesTests
{
    [Fact]
    public async Task InMemoryAuditStore_QueryAsync_Filters_By_DataSubject()
    {
        var store = new InMemoryAuditStore();

        await store.AppendAsync(new AuditRecordBuilder()
            .WithDataSubjectId("user-1")
            .WithField("Email")
            .Build());
        await store.AppendAsync(new AuditRecordBuilder()
            .WithDataSubjectId("user-2")
            .WithField("Phone")
            .Build());

        var records = await store.QueryByDataSubjectAsync("user-1");

        records.Should().ContainSingle();
        records[0].DataSubjectId.Should().Be("user-1");
        records[0].Field.Should().Be("Email");
    }

    [Fact]
    public async Task InMemoryAuditStore_QueryAsync_Respects_AuditQueryBuilder()
    {
        var store = new InMemoryAuditStore();
        var now = DateTimeOffset.UtcNow;

        await store.AppendAsync(new AuditRecordBuilder()
            .WithEntity("Customer")
            .WithField("Email")
            .WithOperation(AuditOperation.Update)
            .WithTimestamp(now.AddMinutes(-10))
            .Build());
        await store.AppendAsync(new AuditRecordBuilder()
            .WithEntity("Customer")
            .WithField("Phone")
            .WithOperation(AuditOperation.Update)
            .WithTimestamp(now)
            .Build());

        var query = new AuditQueryBuilder()
            .ByEntity("Customer")
            .ByOperation(nameof(AuditOperation.Update))
            .OrderByNewest()
            .WithPagination(0, 1)
            .Build();

        var records = await store.QueryAsync(query);

        records.Should().ContainSingle();
        records[0].Field.Should().Be("Phone");
    }

    [Fact]
    public void AuditRecordBuilder_Builds_Custom_Record()
    {
        var timestamp = DateTimeOffset.UtcNow.AddDays(-1);

        var record = new AuditRecordBuilder()
            .WithDataSubjectId("subject-42")
            .WithEntity("Invoice")
            .WithField("Amount")
            .WithOperation(AuditOperation.Delete)
            .WithActorId("admin")
            .WithDetails("Removed by retention workflow")
            .WithTimestamp(timestamp)
            .Build();

        record.DataSubjectId.Should().Be("subject-42");
        record.Entity.Should().Be("Invoice");
        record.Field.Should().Be("Amount");
        record.Operation.Should().Be(AuditOperation.Delete);
        record.ActorId.Should().Be("admin");
        record.Details.Should().Be("Removed by retention workflow");
        record.Timestamp.Should().Be(timestamp);
    }

    [Fact]
    public void AuditQueryBuilder_Builds_Independent_Copy()
    {
        var builder = new AuditQueryBuilder()
            .ByEntity("Customer")
            .ByField("Email")
            .OrderByOldest();

        var query1 = builder.Build();
        var query2 = builder.WithPagination(10, 5).Build();

        query1.Entity.Should().Be("Customer");
        query1.Field.Should().Be("Email");
        query1.Skip.Should().Be(0);
        query1.Take.Should().Be(100);
        query1.OrderByDescending.Should().BeFalse();

        query2.Skip.Should().Be(10);
        query2.Take.Should().Be(5);
    }
}
