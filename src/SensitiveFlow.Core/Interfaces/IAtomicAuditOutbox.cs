using SensitiveFlow.Core.Models;

namespace SensitiveFlow.Core.Interfaces;

/// <summary>Supports appending audit records and enqueuing them in one store transaction.</summary>
public interface IAtomicAuditOutbox : IAuditOutbox
{
    /// <summary>
    /// Writes both sets of records atomically. Returns false without writing anything when
    /// <paramref name="auditStore"/> cannot participate in the same transaction.
    /// </summary>
    Task<bool> TryAppendAndEnqueueAsync(
        IAuditStore auditStore,
        IReadOnlyCollection<AuditRecord> records,
        CancellationToken cancellationToken = default);
}
