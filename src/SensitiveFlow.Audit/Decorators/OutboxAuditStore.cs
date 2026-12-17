using System.Transactions;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Models;
using SensitiveFlow.Audit.Outbox;

namespace SensitiveFlow.Audit.Decorators;

/// <summary>
/// Audit-store decorator that appends to the primary store and then enqueues the
/// same record in an audit outbox for asynchronous downstream delivery.
/// </summary>
/// <remarks>
/// <para>
/// <b>Delivery guarantees:</b>
/// </para>
/// <list type="bullet">
/// <item>
/// <description>
/// <b>Shared store path</b> — an <see cref="IAtomicAuditOutbox"/> can write both records in
/// the same transaction when the inner store is compatible.
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>Ambient path</b> — when the inner store implements <see cref="IAuditStoreTransaction"/>
/// and the outbox implements <see cref="ITransactionalAuditOutbox"/>, both writes execute
/// inside a single <see cref="TransactionScope"/>. EF Core enlists each underlying
/// connection in the ambient transaction so the pair commits or rolls back together.
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>Best-effort path</b> — when either side doesn't advertise transactional support,
/// the audit row commits first, the outbox row commits next, and a failure in between
/// surfaces to the caller as an exception. The audit row remains so the outbox state can
/// be reconciled offline — silently dropping it would hide the failure.
/// </description>
/// </item>
/// </list>
/// </remarks>
public sealed class OutboxAuditStore : IBatchAuditStore
{
    private readonly IAuditStore _inner;
    private readonly IAuditOutbox _outbox;

    /// <summary>Initializes a new instance.</summary>
    public OutboxAuditStore(IAuditStore inner, IAuditOutbox outbox)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    }

    /// <inheritdoc />
    public async Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        if (await TryAppendAtomicallyAsync([record], cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        if (_outbox is not IAtomicAuditOutbox && _outbox is ITransactionalAuditOutbox transactionalOutbox && _inner is IAuditStoreTransaction)
        {
            // Atomic path: wrap both writes in a TransactionScope. EF Core enlists the underlying
            // connection in the ambient transaction so the inner store and outbox commit together.
            using var scope = new TransactionScope(
                TransactionScopeOption.Required,
                new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted },
                TransactionScopeAsyncFlowOption.Enabled);

            await _inner.AppendAsync(record, cancellationToken).ConfigureAwait(false);
            await transactionalOutbox.EnqueueInAmbientTransactionAsync(record, cancellationToken).ConfigureAwait(false);
            SensitiveFlowAuditDiagnostics.RecordEnqueued();

            scope.Complete();
            return;
        }

        // Best-effort path: same as before. The class XML doc describes the failure modes.
        await ExecuteAsync(async ct =>
        {
            await _inner.AppendAsync(record, ct);
            await _outbox.EnqueueAsync(record, ct);
            SensitiveFlowAuditDiagnostics.RecordEnqueued();
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task AppendRangeAsync(IReadOnlyCollection<AuditRecord> records, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (records.Count == 0)
        {
            return;
        }

        if (await TryAppendAtomicallyAsync(records, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        if (_outbox is not IAtomicAuditOutbox && _outbox is ITransactionalAuditOutbox transactionalOutbox && _inner is IAuditStoreTransaction)
        {
            using var scope = new TransactionScope(
                TransactionScopeOption.Required,
                new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted },
                TransactionScopeAsyncFlowOption.Enabled);

            if (_inner is IBatchAuditStore batch)
            {
                await batch.AppendRangeAsync(records, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                foreach (var r in records)
                {
                    await _inner.AppendAsync(r, cancellationToken).ConfigureAwait(false);
                }
            }

            foreach (var r in records)
            {
                await transactionalOutbox.EnqueueInAmbientTransactionAsync(r, cancellationToken).ConfigureAwait(false);
            }

            SensitiveFlowAuditDiagnostics.RecordEnqueued(records.Count);
            scope.Complete();
            return;
        }

        // Best-effort path
        await ExecuteAsync(async ct =>
        {
            if (_inner is IBatchAuditStore batch)
            {
                await batch.AppendRangeAsync(records, ct);
            }
            else
            {
                foreach (var record in records)
                {
                    await _inner.AppendAsync(record, ct);
                }
            }

            foreach (var record in records)
            {
                await _outbox.EnqueueAsync(record, ct);
            }

            SensitiveFlowAuditDiagnostics.RecordEnqueued(records.Count);
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AuditRecord>> QueryAsync(
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default)
        => _inner.QueryAsync(from, to, skip, take, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<AuditRecord>> QueryByDataSubjectAsync(
        string dataSubjectId,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default)
        => _inner.QueryByDataSubjectAsync(dataSubjectId, from, to, skip, take, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default)
        => _inner.QueryAsync(query, cancellationToken);

    /// <inheritdoc />
    public IAsyncEnumerable<AuditRecord> QueryStreamAsync(AuditQuery query, CancellationToken cancellationToken = default)
        => _inner.QueryStreamAsync(query, cancellationToken);

    private async Task<bool> TryAppendAtomicallyAsync(
        IReadOnlyCollection<AuditRecord> records,
        CancellationToken cancellationToken)
    {
        if (_outbox is not IAtomicAuditOutbox atomicOutbox ||
            !await atomicOutbox.TryAppendAndEnqueueAsync(_inner, records, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        SensitiveFlowAuditDiagnostics.RecordEnqueued(records.Count);
        return true;
    }

    private Task ExecuteAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken)
    {
        // When the inner store advertises transaction support, route through it. Note that
        // even in that case the outbox typically opens its own DbContext, so the two writes
        // are not atomic — see the class-level remarks for the consequences.
        if (_outbox is not IAtomicAuditOutbox && _inner is IAuditStoreTransaction transaction)
        {
            return transaction.ExecuteInTransactionAsync(operation, cancellationToken);
        }

        return operation(cancellationToken);
    }
}
