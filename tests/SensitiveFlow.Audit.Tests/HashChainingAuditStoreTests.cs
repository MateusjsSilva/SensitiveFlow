using FluentAssertions;
using NSubstitute;
using SensitiveFlow.Audit.Decorators;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.Core.Integrity;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Models;

namespace SensitiveFlow.Audit.Tests;

public sealed class HashChainingAuditStoreTests
{
    private static AuditRecord Record(string subject = "alice", string field = "Email") => new()
    {
        DataSubjectId = subject,
        Entity = "Customer",
        Field = field,
        Operation = AuditOperation.Update,
        Timestamp = DateTimeOffset.UtcNow,
    };

    [Fact]
    public void Constructor_RejectsNullInner()
    {
        var act = () => new HashChainingAuditStore(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task AppendAsync_RejectsNullRecord()
    {
        var sut = new HashChainingAuditStore(new InMemoryAuditStore());
        var act = () => sut.AppendAsync(null!);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task AppendRangeAsync_RejectsNullRecords()
    {
        var sut = new HashChainingAuditStore(new InMemoryAuditStore());
        var act = () => sut.AppendRangeAsync(null!);
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task AppendRangeAsync_EmptyCollection_DoesNotTouchInner()
    {
        var inner = Substitute.For<IBatchAuditStore>();
        inner.QueryAsync(Arg.Any<AuditQuery>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<AuditRecord>());

        var sut = new HashChainingAuditStore(inner);
        await sut.AppendRangeAsync([]);

        await inner.DidNotReceive().AppendRangeAsync(Arg.Any<IReadOnlyCollection<AuditRecord>>(), Arg.Any<CancellationToken>());
        await inner.DidNotReceive().AppendAsync(Arg.Any<AuditRecord>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AppendAsync_FirstRecord_HasNullPreviousAndComputedCurrentHash()
    {
        var inner = new InMemoryAuditStore();
        var sut = new HashChainingAuditStore(inner);

        var record = Record();
        await sut.AppendAsync(record);

        var stored = inner.Records.Single();
        stored.PreviousRecordHash.Should().BeNull();
        stored.CurrentRecordHash.Should().NotBeNullOrWhiteSpace();
        stored.CurrentRecordHash.Should().Be(AuditRecordIntegrityHelper.ComputeRecordHash(record));
    }

    [Fact]
    public async Task AppendAsync_SecondRecord_LinksToFirstHash()
    {
        var inner = new InMemoryAuditStore();
        var sut = new HashChainingAuditStore(inner);

        await sut.AppendAsync(Record(field: "Email"));
        await sut.AppendAsync(Record(field: "Phone"));

        var first = inner.Records[0];
        var second = inner.Records[1];

        second.PreviousRecordHash.Should().Be(first.CurrentRecordHash);
        second.CurrentRecordHash.Should().NotBe(first.CurrentRecordHash);
    }

    [Fact]
    public async Task AppendRangeAsync_ChainsAllRecordsInBatch()
    {
        var inner = new InMemoryAuditStore();
        var sut = new HashChainingAuditStore(inner);

        await sut.AppendRangeAsync([
            Record(field: "FullName"),
            Record(field: "Email"),
            Record(field: "Phone"),
        ]);

        inner.Records.Should().HaveCount(3);
        inner.Records[0].PreviousRecordHash.Should().BeNull();
        inner.Records[1].PreviousRecordHash.Should().Be(inner.Records[0].CurrentRecordHash);
        inner.Records[2].PreviousRecordHash.Should().Be(inner.Records[1].CurrentRecordHash);
    }

    [Fact]
    public async Task AppendRangeAsync_AfterSingleAppend_LinksFirstBatchRecordToPriorHash()
    {
        var inner = new InMemoryAuditStore();
        var sut = new HashChainingAuditStore(inner);

        await sut.AppendAsync(Record(field: "FullName"));
        await sut.AppendRangeAsync([Record(field: "Email"), Record(field: "Phone")]);

        inner.Records.Should().HaveCount(3);
        inner.Records[1].PreviousRecordHash.Should().Be(inner.Records[0].CurrentRecordHash);
        inner.Records[2].PreviousRecordHash.Should().Be(inner.Records[1].CurrentRecordHash);
    }

    [Fact]
    public async Task ProducedChain_VerifiesViaIntegrityHelper()
    {
        var inner = new InMemoryAuditStore();
        var sut = new HashChainingAuditStore(inner);

        await sut.AppendRangeAsync([
            Record(field: "FullName"),
            Record(field: "Email"),
            Record(field: "Phone"),
            Record(field: "Address"),
        ]);

        var (isValid, brokenAt) = AuditRecordIntegrityHelper.VerifyAuditChain(inner.Records);

        isValid.Should().BeTrue();
        brokenAt.Should().Be(-1);
    }

    [Fact]
    public async Task ProducedChain_DetectsTamperingViaIntegrityHelper()
    {
        var inner = new InMemoryAuditStore();
        var sut = new HashChainingAuditStore(inner);

        await sut.AppendRangeAsync([Record(field: "A"), Record(field: "B"), Record(field: "C")]);

        // Tamper: modify the Field of the middle record. CurrentRecordHash should no
        // longer match the recomputed hash, so VerifyAuditChain must flag the failure.
        var tampered = inner.Records.ToList();
        tampered[1] = tampered[1] with { Field = "B-TAMPERED" };

        var (isValid, brokenAt) = AuditRecordIntegrityHelper.VerifyAuditChain(tampered);

        isValid.Should().BeFalse();
        brokenAt.Should().Be(1);
    }

    [Fact]
    public async Task AppendAsync_FirstAppend_LoadsLastHashFromInnerStore()
    {
        // Simulates a process restart: store already has a record from a previous run.
        // The decorator must lazy-load that hash so the new append links to it.
        var preexistingHash = "preexisting-hash";
        var inner = new InMemoryAuditStore();
        inner.Records.Add(Record(field: "OldField") with
        {
            Timestamp = DateTimeOffset.UtcNow.AddMinutes(-5),
            CurrentRecordHash = preexistingHash,
        });

        var sut = new HashChainingAuditStore(inner);
        await sut.AppendAsync(Record(field: "NewField"));

        var newRecord = inner.Records.Last();
        newRecord.PreviousRecordHash.Should().Be(preexistingHash);
    }

    [Fact]
    public async Task AppendAsync_DelegatesQueryMethodsToInner()
    {
        var inner = Substitute.For<IAuditStore>();
        inner.QueryAsync(Arg.Any<AuditQuery>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<AuditRecord>());

        var sut = new HashChainingAuditStore(inner);

        await sut.QueryAsync(from: null, to: null);
        await inner.Received(1).QueryAsync(
            Arg.Any<DateTimeOffset?>(), Arg.Any<DateTimeOffset?>(),
            Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());

        await sut.QueryByDataSubjectAsync("alice");
        await inner.Received(1).QueryByDataSubjectAsync(
            "alice", Arg.Any<DateTimeOffset?>(), Arg.Any<DateTimeOffset?>(),
            Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AppendRangeAsync_FallsBackToAppendAsync_WhenInnerIsNotBatchStore()
    {
        // Inner is plain IAuditStore (not IBatchAuditStore). Decorator must still chain
        // records and append them one by one.
        var inner = new NonBatchInMemoryStore();
        var sut = new HashChainingAuditStore(inner);

        await sut.AppendRangeAsync([Record(field: "A"), Record(field: "B")]);

        inner.Records.Should().HaveCount(2);
        inner.AppendCallCount.Should().Be(2);
        inner.Records[1].PreviousRecordHash.Should().Be(inner.Records[0].CurrentRecordHash);
    }

    [Fact]
    public async Task AppendAsync_ConcurrentCalls_ProduceUnforkedChain()
    {
        var inner = new InMemoryAuditStore();
        var sut = new HashChainingAuditStore(inner);

        var tasks = Enumerable.Range(0, 20)
            .Select(i => sut.AppendAsync(Record(field: $"F{i}")))
            .ToArray();

        await Task.WhenAll(tasks);

        inner.Records.Should().HaveCount(20);

        // Every record after the first must link to some record's CurrentRecordHash —
        // the chain is sequential, no forks even under concurrent appends.
        for (int i = 1; i < inner.Records.Count; i++)
        {
            inner.Records[i].PreviousRecordHash.Should().Be(inner.Records[i - 1].CurrentRecordHash);
        }
    }

    /// <summary>
    /// Minimal in-memory batch store that records calls and order.
    /// </summary>
    private sealed class InMemoryAuditStore : IBatchAuditStore
    {
        public List<AuditRecord> Records { get; } = [];
        public int AppendCallCount { get; private set; }
        public int AppendRangeCallCount { get; private set; }

        public Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default)
        {
            AppendCallCount++;
            Records.Add(record);
            return Task.CompletedTask;
        }

        public Task AppendRangeAsync(IReadOnlyCollection<AuditRecord> records, CancellationToken cancellationToken = default)
        {
            AppendRangeCallCount++;
            Records.AddRange(records);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AuditRecord>> QueryAsync(
            DateTimeOffset? from = null, DateTimeOffset? to = null,
            int skip = 0, int take = 100, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AuditRecord> result = Records.OrderByDescending(r => r.Timestamp).Skip(skip).Take(take).ToList();
            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<AuditRecord>> QueryByDataSubjectAsync(
            string dataSubjectId,
            DateTimeOffset? from = null, DateTimeOffset? to = null,
            int skip = 0, int take = 100, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AuditRecord> result = Records.Where(r => r.DataSubjectId == dataSubjectId)
                .OrderByDescending(r => r.Timestamp).Skip(skip).Take(take).ToList();
            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AuditRecord> result = Records.OrderByDescending(r => r.Timestamp).Skip(query.Skip).Take(query.Take).ToList();
            return Task.FromResult(result);
        }
    }

    /// <summary>
    /// Bare <see cref="IAuditStore"/> (NOT <see cref="IBatchAuditStore"/>) to exercise
    /// the decorator's one-by-one fallback path inside <c>AppendRangeAsync</c>.
    /// </summary>
    private sealed class NonBatchInMemoryStore : IAuditStore
    {
        public List<AuditRecord> Records { get; } = [];
        public int AppendCallCount { get; private set; }

        public Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default)
        {
            AppendCallCount++;
            Records.Add(record);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AuditRecord>> QueryAsync(
            DateTimeOffset? from = null, DateTimeOffset? to = null,
            int skip = 0, int take = 100, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AuditRecord> result = Records.OrderByDescending(r => r.Timestamp).Skip(skip).Take(take).ToList();
            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<AuditRecord>> QueryByDataSubjectAsync(
            string dataSubjectId,
            DateTimeOffset? from = null, DateTimeOffset? to = null,
            int skip = 0, int take = 100, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AuditRecord> result = Records.Where(r => r.DataSubjectId == dataSubjectId)
                .OrderByDescending(r => r.Timestamp).Skip(skip).Take(take).ToList();
            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<AuditRecord> result = Records.OrderByDescending(r => r.Timestamp).Skip(query.Skip).Take(query.Take).ToList();
            return Task.FromResult(result);
        }
    }
}
