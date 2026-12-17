using SensitiveFlow.Core.Models;

namespace SensitiveFlow.Core.Interfaces;

/// <summary>
/// Capability marker for <see cref="IAuditOutbox"/> implementations that can enlist
/// their write in the ambient transaction of the surrounding audit store.
/// </summary>
/// <remarks>
/// <para>
/// When an outbox implements this interface and the inner store implements
/// <see cref="IAuditStoreTransaction"/>, <c>OutboxAuditStore</c> can wrap both writes in
/// a <see cref="System.Transactions.TransactionScope"/>. It prefers the provider-specific
/// path for outboxes implementing <see cref="IAtomicAuditOutbox"/>.
/// </para>
/// <para>
/// Implementations must use a connection provider that participates in ambient
/// <c>System.Transactions</c> — both SQL Server (via <c>SqlConnection.EnlistTransaction</c>)
/// and PostgreSQL (via Npgsql) honour this out of the box. Apps that need cross-database
/// atomicity will need a distributed transaction coordinator (MSDTC on Windows); on Linux
/// the lightweight transaction is the only supported mode.
/// </para>
/// </remarks>
public interface ITransactionalAuditOutbox : IAuditOutbox
{
    /// <summary>
    /// Enqueues an audit record while honouring the ambient <c>System.Transactions</c>
    /// transaction, if one is active. Falls back to the default <see cref="IAuditOutbox.EnqueueAsync"/>
    /// behaviour otherwise.
    /// </summary>
    /// <remarks>
    /// Callers must wrap the entire pair of writes in a <see cref="System.Transactions.TransactionScope"/>
    /// (typically via <c>SensitiveFlow.Audit.Decorators.OutboxAuditStore</c>) and call
    /// <c>Complete()</c> only after both writes succeed. Implementations should enlist their
    /// connection via the active <see cref="System.Transactions.Transaction.Current"/>.
    /// </remarks>
    Task EnqueueInAmbientTransactionAsync(AuditRecord record, CancellationToken cancellationToken = default);
}
