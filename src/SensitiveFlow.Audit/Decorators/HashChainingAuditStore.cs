using SensitiveFlow.Core.Integrity;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Models;

namespace SensitiveFlow.Audit.Decorators;

/// <summary>
/// Decorates an <see cref="IAuditStore"/> so that every appended record carries a
/// SHA-256 hash of its own immutable fields (<see cref="AuditRecord.CurrentRecordHash"/>)
/// linked to the previous record's hash (<see cref="AuditRecord.PreviousRecordHash"/>).
/// </summary>
/// <remarks>
/// <para>
/// Tampering with any persisted record — modification, deletion, or reordering — breaks
/// the chain and is detectable via <see cref="AuditRecordIntegrityHelper.VerifyAuditChain"/>.
/// </para>
/// <para>
/// Appends are serialized through a <see cref="SemaphoreSlim"/> because the chain is
/// inherently sequential: two concurrent appends would otherwise pick the same
/// "previous" hash and produce a forked chain. The last hash is cached in memory and
/// lazy-loaded from the store on first use to survive process restarts.
/// </para>
/// <para>
/// The decorator delegates all query methods to the inner store unchanged.
/// </para>
/// </remarks>
public sealed class HashChainingAuditStore : IBatchAuditStore
{
    private readonly IAuditStore _inner;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _lastHash;
    private bool _lastHashLoaded;

    /// <summary>Initializes a new instance of <see cref="HashChainingAuditStore"/>.</summary>
    /// <param name="inner">The underlying audit store to decorate.</param>
    public HashChainingAuditStore(IAuditStore inner)
    {
        ArgumentNullException.ThrowIfNull(inner);
        _inner = inner;
    }

    /// <inheritdoc />
    public async Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLastHashLoadedAsync(cancellationToken).ConfigureAwait(false);

            var currentHash = AuditRecordIntegrityHelper.ComputeRecordHash(record);
            var chained = record with
            {
                PreviousRecordHash = _lastHash,
                CurrentRecordHash = currentHash,
            };

            await _inner.AppendAsync(chained, cancellationToken).ConfigureAwait(false);
            _lastHash = currentHash;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task AppendRangeAsync(IReadOnlyCollection<AuditRecord> records, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (records.Count == 0)
        {
            return;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureLastHashLoadedAsync(cancellationToken).ConfigureAwait(false);

            var chained = new List<AuditRecord>(records.Count);
            var previousHash = _lastHash;
            string? newestHash = null;

            foreach (var record in records)
            {
                var currentHash = AuditRecordIntegrityHelper.ComputeRecordHash(record);
                chained.Add(record with
                {
                    PreviousRecordHash = previousHash,
                    CurrentRecordHash = currentHash,
                });
                previousHash = currentHash;
                newestHash = currentHash;
            }

            if (_inner is IBatchAuditStore batch)
            {
                await batch.AppendRangeAsync(chained, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                foreach (var record in chained)
                {
                    await _inner.AppendAsync(record, cancellationToken).ConfigureAwait(false);
                }
            }

            _lastHash = newestHash;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AuditRecord>> QueryAsync(
        DateTimeOffset? from = null, DateTimeOffset? to = null,
        int skip = 0, int take = 100, CancellationToken cancellationToken = default)
        => _inner.QueryAsync(from, to, skip, take, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<AuditRecord>> QueryByDataSubjectAsync(
        string dataSubjectId,
        DateTimeOffset? from = null, DateTimeOffset? to = null,
        int skip = 0, int take = 100, CancellationToken cancellationToken = default)
        => _inner.QueryByDataSubjectAsync(dataSubjectId, from, to, skip, take, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default)
        => _inner.QueryAsync(query, cancellationToken);

    /// <inheritdoc />
    public IAsyncEnumerable<AuditRecord> QueryStreamAsync(AuditQuery query, CancellationToken cancellationToken = default)
        => _inner.QueryStreamAsync(query, cancellationToken);

    private async Task EnsureLastHashLoadedAsync(CancellationToken cancellationToken)
    {
        if (_lastHashLoaded)
        {
            return;
        }

        // Load the most recent record once at startup so the chain survives process restarts.
        // Default AuditQuery orders by Timestamp descending.
        var newest = await _inner.QueryAsync(
            new AuditQuery().WithPagination(0, 1),
            cancellationToken).ConfigureAwait(false);

        _lastHash = newest.Count > 0 ? newest[0].CurrentRecordHash : null;
        _lastHashLoaded = true;
    }
}
