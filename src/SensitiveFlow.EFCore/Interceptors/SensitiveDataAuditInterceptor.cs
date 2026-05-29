using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Models;
using SensitiveFlow.Core.Profiles;
using SensitiveFlow.Core.Reflection;
using SensitiveFlow.EFCore.Context;

namespace SensitiveFlow.EFCore.Interceptors;

/// <summary>
/// EF Core interceptor that automatically emits <see cref="AuditRecord"/> entries for
/// any entity property decorated with <see cref="PersonalDataAttribute"/> or
/// <see cref="SensitiveDataAttribute"/> when changes are saved.
/// </summary>
/// <remarks>
/// <b>IMPORTANT:</b> Always use <c>DbContext.SaveChangesAsync</c> instead of <c>SaveChanges</c> when using
/// this interceptor in ASP.NET Core or any async context. The sync overrides block the thread and can cause
/// deadlocks under high concurrency due to the async I/O required for audit record flushing.
/// Only use sync methods in console apps, Windows services, or offline batch processing.
/// </remarks>
public sealed class SensitiveDataAuditInterceptor : SaveChangesInterceptor
{
    private readonly IAuditStore _auditStore;
    private readonly IAuditContext? _fallbackAuditContext;
    private readonly IPseudonymizer? _fallbackPseudonymizer;
    private readonly ConditionalWeakTable<DbContext, PendingAuditRecords> _pendingRecords = new();

    /// <summary>
    /// Initializes a new instance of <see cref="SensitiveDataAuditInterceptor"/>.
    /// </summary>
    /// <remarks>
    /// The interceptor is designed to be registered as <b>singleton</b>. <see cref="IAuditStore"/>
    /// is singleton by design. <see cref="IAuditContext"/> and <see cref="IPseudonymizer"/> are
    /// resolved per <c>SaveChanges</c> call from the active <see cref="DbContext"/>'s service
    /// provider, so request-scoped implementations (e.g. <c>HttpAuditContext</c>) flow through
    /// correctly even though the interceptor itself is shared. The ctor-supplied instances are
    /// kept only as fallbacks for tests or non-DI scenarios.
    /// </remarks>
    public SensitiveDataAuditInterceptor(
        IAuditStore auditStore,
        IAuditContext? auditContext = null,
        IPseudonymizer? pseudonymizer = null)
    {
        _auditStore = auditStore;
        _fallbackAuditContext = auditContext;
        _fallbackPseudonymizer = pseudonymizer;
    }

    private IAuditContext ResolveAuditContext(DbContext context)
        => GetAppServiceProvider(context)?.GetService<IAuditContext>()
            ?? _fallbackAuditContext
            ?? NullAuditContext.Instance;

    private IPseudonymizer? ResolvePseudonymizer(DbContext context)
        => GetAppServiceProvider(context)?.GetService<IPseudonymizer>() ?? _fallbackPseudonymizer;

    private static IServiceProvider? GetAppServiceProvider(DbContext context)
        => context.GetService<IDbContextOptions>()
            .FindExtension<CoreOptionsExtension>()?
            .ApplicationServiceProvider;

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            await CaptureAuditRecordsAsync(eventData.Context, cancellationToken).ConfigureAwait(false);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// <b>⚠ DEADLOCK RISK:</b> Capture may call <c>IPseudonymizer.PseudonymizeAsync</c>, and this
    /// sync override blocks the calling thread via <c>Task.Run(...).GetAwaiter().GetResult()</c>.
    /// In ASP.NET Core the thread-pool synchronization context makes blocking on async code unsafe
    /// under high concurrency. <b>DO NOT USE IN ASP.NET CORE.</b> Always use
    /// <c>DbContext.SaveChangesAsync</c>. This method is safe only in console apps or background jobs.
    /// </remarks>
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            // Task.Run detaches from any captured SynchronizationContext (e.g. ASP.NET Core's
            // request-thread context) so the inner await doesn't deadlock waiting for it to
            // resume — see the override remarks above for the caveats.
            var ctx = eventData.Context;
            Task.Run(() => CaptureAuditRecordsAsync(ctx, CancellationToken.None)).GetAwaiter().GetResult();
        }

        return base.SavingChanges(eventData, result);
    }

    /// <inheritdoc />
    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            await FlushAuditRecordsAsync(eventData.Context, cancellationToken);
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// <b>⚠ DEADLOCK RISK:</b> Flushing audit records requires async I/O. To avoid the
    /// classic sync-over-async deadlock on ASP.NET Core's thread-pool, we run the flush
    /// via <see cref="Task.Run(Func{Task})"/>, which detaches from any captured
    /// <see cref="SynchronizationContext"/>. This is still a synchronous wait — prefer
    /// <c>SaveChangesAsync</c> in any concurrent host.
    /// </remarks>
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (eventData.Context is not null)
        {
            var context = eventData.Context;
            Task.Run(() => FlushAuditRecordsAsync(context, CancellationToken.None)).GetAwaiter().GetResult();
        }

        return base.SavedChanges(eventData, result);
    }

    /// <inheritdoc />
    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        if (eventData.Context is not null)
        {
            _pendingRecords.Remove(eventData.Context);
        }

        base.SaveChangesFailed(eventData);
    }

    /// <inheritdoc />
    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            _pendingRecords.Remove(eventData.Context);
        }

        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private async Task CaptureAuditRecordsAsync(DbContext context, CancellationToken cancellationToken)
    {
        // When AutoDetectChangesEnabled is true (the default), EF Core runs DetectChanges()
        // immediately before SavingChanges fires, so we'd be doing duplicate work to call it
        // again. When the host disabled auto-detection for perf, we still need fresh entries —
        // otherwise modified-state changes are missed and audit rows are dropped silently.
        if (!context.ChangeTracker.AutoDetectChangesEnabled)
        {
            context.ChangeTracker.DetectChanges();
        }

        var entries = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                     && SensitiveMemberCache.GetSensitiveProperties(e.Entity.GetType()).Count > 0)
            .ToList();

        if (entries.Count == 0)
        {
            return;
        }

        var timestamp = DateTimeOffset.UtcNow;
        var auditContext = ResolveAuditContext(context);
        var pseudonymizer = ResolvePseudonymizer(context);
        var actorId = auditContext.ActorId;
        var ipToken = auditContext.IpAddressToken;

        foreach (var entry in entries)
        {
            var entityType = entry.Entity.GetType();
            var sensitiveProperties = SensitiveMemberCache.GetSensitiveProperties(entityType);
            var entityName = entityType.Name;
            var operation = MapOperation(entry.State);
            var dataSubjectId = ResolveDataSubjectId(entry, context);

            foreach (var property in sensitiveProperties)
            {
                var auditAction = ResolveAuditAction(property);

                if (entry.State == EntityState.Modified)
                {
                    var propEntry = entry.Property(property.Name);
                    if (!propEntry.IsModified)
                    {
                        continue;
                    }
                }

                var details = await BuildAuditDetailsAsync(entry.Entity, property, auditAction, pseudonymizer, cancellationToken).ConfigureAwait(false);

                var record = new AuditRecord
                {
                    DataSubjectId = dataSubjectId,
                    Entity = entityName,
                    Field = property.Name,
                    Operation = operation,
                    Timestamp = timestamp,
                    ActorId = actorId,
                    IpAddressToken = ipToken,
                    Details = details
                };

                var pending = _pendingRecords.GetOrCreateValue(context);
                pending.Records.Add(record);
            }
        }
    }

    private const string NullValueMarker = "[NULL]";
    private const string PseudonymizerUnavailableMarker = "[PSEUDONYMIZER_UNAVAILABLE]";

    private static async Task<string?> BuildAuditDetailsAsync(
        object entity,
        System.Reflection.PropertyInfo property,
        OutputRedactionAction action,
        IPseudonymizer? pseudonymizer,
        CancellationToken cancellationToken)
    {
        if (action == OutputRedactionAction.None)
        {
            return null;
        }

        var value = property.CanRead ? property.GetValue(entity) : null;
        var text = value?.ToString();

        // Distinguish "value was null/empty" from "redaction produced an empty/missing result".
        // Without this, a null DB column and a misconfigured pseudonymizer both showed [REDACTED],
        // which makes diagnosing wiring problems painful.
        if (string.IsNullOrEmpty(text))
        {
            return $"Audit redaction action: {action}; value: {NullValueMarker}.";
        }

        var protectedValue = action switch
        {
            OutputRedactionAction.Redact => SensitiveFlowDefaults.RedactedPlaceholder,
            OutputRedactionAction.Mask => MaskValue(text, property.Name),
            OutputRedactionAction.Pseudonymize => await PseudonymizeValueAsync(text, pseudonymizer, cancellationToken).ConfigureAwait(false),
            _ => null,
        };

        return protectedValue is null
            ? $"Audit redaction action: {action}."
            : $"Audit redaction action: {action}; value: {protectedValue}.";
    }

    private static async Task<string> PseudonymizeValueAsync(string text, IPseudonymizer? pseudonymizer, CancellationToken cancellationToken)
    {
        if (pseudonymizer is null)
        {
            // Surfaces a config problem (no IPseudonymizer registered) instead of masquerading as a redacted value.
            return PseudonymizerUnavailableMarker;
        }

        // Use the async API so the interceptor never blocks on synchronous-over-async I/O.
        // Falling back to the deprecated sync overload would risk thread-pool starvation in ASP.NET Core.
        return await pseudonymizer.PseudonymizeAsync(text, cancellationToken).ConfigureAwait(false);
    }

    private static string MaskValue(string text, string propertyName)
    {
        if (propertyName.Contains("Email", StringComparison.OrdinalIgnoreCase))
        {
            var at = text.IndexOf('@', StringComparison.Ordinal);
            return at > 1
                ? text[0] + new string('*', at - 1) + text[at..]
                : GenericMask(text);
        }

        return GenericMask(text);
    }

    private static OutputRedactionAction ResolveAuditAction(System.Reflection.PropertyInfo property)
    {
        var contextual = property.GetCustomAttributes(typeof(RedactionAttribute), inherit: true)
            .OfType<RedactionAttribute>()
            .FirstOrDefault();
        return contextual?.ForContext(RedactionContext.Audit) ?? OutputRedactionAction.None;
    }

    private static string GenericMask(string text)
    {
        if (text.Length == 1)
        {
            return "*";
        }

        return string.Create(text.Length, text, static (span, source) =>
        {
            span[0] = source[0];
            for (var i = 1; i < span.Length; i++)
            {
                span[i] = '*';
            }
        });
    }

    private async Task FlushAuditRecordsAsync(DbContext context, CancellationToken cancellationToken)
    {
        if (!_pendingRecords.TryGetValue(context, out var pending) || pending.Records.Count == 0)
        {
            return;
        }

        _pendingRecords.Remove(context);

        if (_auditStore is IBatchAuditStore batchStore)
        {
            await batchStore.AppendRangeAsync(pending.Records, cancellationToken);
            return;
        }

        foreach (var record in pending.Records)
        {
            await _auditStore.AppendAsync(record, cancellationToken);
        }
    }

    [ExcludeFromCodeCoverage]
    private static AuditOperation MapOperation(EntityState state) => state switch
    {
        EntityState.Added    => AuditOperation.Create,
        EntityState.Modified => AuditOperation.Update,
        EntityState.Deleted  => AuditOperation.Delete,
        _                    => AuditOperation.Access,
    };

    private static string ResolveDataSubjectId(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry, DbContext context)
    {
        var entity = entry.Entity;
        var type = entity.GetType();

        // First, check for CompositeDataSubjectId attribute
        var compositeAttr = type.GetCustomAttributes(typeof(CompositeDataSubjectIdAttribute), inherit: true)
            .OfType<CompositeDataSubjectIdAttribute>()
            .FirstOrDefault();

        if (compositeAttr is not null)
        {
            return ResolveCompositeDataSubjectId(entity, type, compositeAttr);
        }

        // Then: a property carrying [DataSubjectId]
        var prop = SensitiveMemberCache.GetDataSubjectIdProperty(type)
                   ?? type.GetProperty("DataSubjectId")
                   ?? type.GetProperty("UserId");

        if (prop is null)
        {
            // Owned EF types inherit the data subject from their owner — the audit trail
            // for a customer's owned profile correlates to the customer, not to a phantom
            // subject on the profile itself.
            if (entry.Metadata.IsOwned())
            {
                var ownerEntry = FindOwnerEntry(entry, context);
                if (ownerEntry is not null)
                {
                    return ResolveDataSubjectId(ownerEntry, context);
                }
            }

            throw new InvalidOperationException(
                $"Entity '{type.Name}' has no data subject identifier. Mark the relevant property with " +
                "[DataSubjectId], name it 'DataSubjectId' (or legacy 'UserId'), or declare " +
                "[CompositeDataSubjectId(...)] on the class. The database-generated 'Id' is not used " +
                "automatically because it is not under the application's control at SaveChanges time.");
        }

        ValidateDataSubjectIdType(prop, type);

        var value = prop.GetValue(entity)?.ToString();
        if (string.IsNullOrEmpty(value))
        {
            throw new InvalidOperationException(
                $"Entity '{type.Name}' declares '{prop.Name}' but its value is null or empty at SaveChanges time. " +
                "Audit records require a stable subject identifier — set it before persisting.");
        }

        return value;
    }

    private static Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry? FindOwnerEntry(
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry ownedEntry, DbContext context)
    {
        var ownership = ownedEntry.Metadata.FindOwnership();
        if (ownership is null)
        {
            return null;
        }

        var principalClrType = ownership.PrincipalEntityType.ClrType;
        var ownedInstance = ownedEntry.Entity;

        foreach (var candidate in context.ChangeTracker.Entries())
        {
            if (!principalClrType.IsInstanceOfType(candidate.Entity))
            {
                continue;
            }

            foreach (var nav in candidate.Navigations)
            {
                var navValue = nav.CurrentValue;
                if (navValue is null)
                {
                    continue;
                }

                if (ReferenceEquals(navValue, ownedInstance))
                {
                    return candidate;
                }

                if (navValue is System.Collections.IEnumerable items)
                {
                    foreach (var item in items)
                    {
                        if (ReferenceEquals(item, ownedInstance))
                        {
                            return candidate;
                        }
                    }
                }
            }
        }

        return null;
    }

    private static string ResolveCompositeDataSubjectId(object entity, Type type, CompositeDataSubjectIdAttribute attr)
    {
        var values = new List<string>();

        foreach (var propertyName in attr.PropertyNames)
        {
            var prop = type.GetProperty(propertyName);
            if (prop is null)
            {
                throw new InvalidOperationException(
                    $"Entity '{type.Name}' declares [CompositeDataSubjectId] with property '{propertyName}', but no such property exists.");
            }

            var value = prop.GetValue(entity)?.ToString();
            if (string.IsNullOrEmpty(value))
            {
                throw new InvalidOperationException(
                    $"Entity '{type.Name}' declares [CompositeDataSubjectId] with property '{propertyName}', but its value is null or empty at SaveChanges time. " +
                    "All composite key properties must have values before persisting.");
            }

            values.Add($"{propertyName}:{value}");
        }

        return string.Join(";", values);
    }

    private static void ValidateDataSubjectIdType(System.Reflection.PropertyInfo prop, Type entityType)
    {
        var propType = prop.PropertyType;

        // Allow string and Guid (or Guid?)
        var isString = propType == typeof(string);
        var isGuid = propType == typeof(Guid);
        var isNullableGuid = propType == typeof(Guid?);

        if (!isString && !isGuid && !isNullableGuid)
        {
            throw new InvalidOperationException(
                $"Entity '{entityType.Name}' property '{prop.Name}' has type '{propType.Name}'. " +
                "DataSubjectId must be 'string' or 'Guid' to ensure stable, globally unique identifiers. " +
                "Auto-increment integers and other types can lead to ID collisions after recycle. " +
                "For non-string types, wrap in a Guid or convert to a stable string format (e.g., public string DataSubjectId => UserId.ToString(\"X\")).");
        }
    }

    private sealed class PendingAuditRecords
    {
        public List<AuditRecord> Records { get; } = [];
    }
}
