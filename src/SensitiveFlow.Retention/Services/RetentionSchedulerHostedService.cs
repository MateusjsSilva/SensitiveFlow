using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SensitiveFlow.Core.Interfaces;

namespace SensitiveFlow.Retention.Services;

/// <summary>
/// Background service that periodically evaluates and applies retention policies to entities
/// with expired <see cref="SensitiveFlow.Core.Attributes.RetentionDataAttribute"/> fields.
/// </summary>
/// <remarks>
/// <para>
/// This service runs on a configurable interval and queries all entities via
/// <see cref="RetentionExecutor"/> to apply expiration policies automatically.
/// It is intended to run in production environments where retention compliance is required.
/// </para>
/// <para>
/// <b>Entity Discovery:</b> The scheduler uses reflection to discover all DbSet properties
/// in the provided DbContext type and processes each one. Entities without
/// <see cref="SensitiveFlow.Core.Attributes.RetentionDataAttribute"/>-decorated properties
/// are skipped.
/// </para>
/// <para>
/// <b>Error Handling:</b> If the scheduler encounters an error, it logs the exception and
/// continues to the next interval. No exceptions are thrown to avoid crashing the host.
/// </para>
/// </remarks>
public sealed class RetentionSchedulerHostedService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly RetentionSchedulerOptions _options;
    private readonly ILogger<RetentionSchedulerHostedService> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="RetentionSchedulerHostedService"/>.
    /// </summary>
    /// <param name="serviceProvider">Service provider to resolve DbContext and RetentionExecutor.</param>
    /// <param name="options">Configuration for the scheduler.</param>
    /// <param name="logger">Logger for diagnostic messages.</param>
    public RetentionSchedulerHostedService(
        IServiceProvider serviceProvider,
        RetentionSchedulerOptions options,
        ILogger<RetentionSchedulerHostedService> logger)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "RetentionSchedulerHostedService starting; will run every {Interval}",
            _options.Interval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Initial delay: wait before first execution
                if (_options.InitialDelay > TimeSpan.Zero)
                {
                    await Task.Delay(_options.InitialDelay, stoppingToken);
                }

                _logger.LogInformation("Starting retention evaluation cycle");

                await ExecuteRetentionAsync(stoppingToken);

                _logger.LogInformation("Retention evaluation cycle completed successfully");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("RetentionSchedulerHostedService is stopping");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during retention evaluation cycle");
            }

            // Wait for next interval
            try
            {
                await Task.Delay(_options.Interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    // Cache reflected DbSet enumeration accessors so we don't pay reflection cost on every cycle.
    // Key is the entity CLR type; the delegate paginates the DbSet via Skip/Take and returns the
    // current page as List<object>.
    private static readonly ConcurrentDictionary<Type, Func<DbContext, int, int, CancellationToken, Task<List<object>>>> PagedReadCache = new();

    // Cache the retention-date property per entity type. A null sentinel means the type has no
    // recognised date property and should be skipped — see GetRetentionReferenceDate.
    private static readonly ConcurrentDictionary<Type, PropertyInfo?> DatePropertyCache = new();

    private async Task ExecuteRetentionAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateAsyncScope();

        var dbContextType = _options.DbContextType;
        var dbContext = scope.ServiceProvider.GetService(dbContextType) as DbContext;

        if (dbContext is null)
        {
            _logger.LogWarning(
                "Could not resolve DbContext of type {DbContextType}",
                dbContextType.Name);
            return;
        }

        var executor = scope.ServiceProvider.GetRequiredService<RetentionExecutor>();

        // Discover all DbSet<T> properties on the configured DbContext type. Properties without
        // RetentionData-annotated members will produce empty reports — they're cheap to enumerate
        // but never write anything.
        var dbSetProperties = dbContextType
            .GetProperties()
            .Where(p => p.PropertyType.IsGenericType &&
                        p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
            .ToList();

        _logger.LogInformation("Found {DbSetCount} DbSet properties to evaluate", dbSetProperties.Count);

        var totalExpired = 0;
        var totalAnonymized = 0;
        var totalDeleted = 0;
        var pageSize = Math.Max(1, _options.PageSize);

        foreach (var dbSetProperty in dbSetProperties)
        {
            var entityType = dbSetProperty.PropertyType.GetGenericArguments()[0];

            // Skip entity types with no date column we can use — otherwise GetRetentionReferenceDate
            // used to return DateTimeOffset.UtcNow and entities never appeared expired. That made
            // retention silently no-op for those tables, which is worse than logging once and skipping.
            if (GetCachedDateProperty(entityType) is null)
            {
                _logger.LogDebug(
                    "Skipping {EntityType}: no CreatedAt/CreatedDate/DateCreated DateTime[Offset] property found.",
                    entityType.Name);
                continue;
            }

            try
            {
                await ProcessDbSetAsync(
                    dbContext,
                    entityType,
                    executor,
                    pageSize,
                    refExpired: count => totalExpired += count,
                    refAnonymized: count => totalAnonymized += count,
                    refDeleted: count => totalDeleted += count,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error evaluating retention for entity type {EntityType}", entityType.Name);
            }
        }

        _logger.LogInformation(
            "Retention cycle completed: {Total} entities expired, {Anonymized} anonymized, {Deleted} deleted",
            totalExpired,
            totalAnonymized,
            totalDeleted);
    }

    /// <summary>
    /// Paginates <paramref name="dbContext"/>'s DbSet for <paramref name="entityType"/> and applies
    /// retention to each page, saving between pages so memory stays bounded.
    /// </summary>
    /// <remarks>
    /// FK ordering caveat: each page calls SaveChangesAsync, so DELETE operations for entities in
    /// different DbSets are flushed independently rather than as one batch. Apps with cross-table
    /// FK dependencies should declare cascade behaviour at the model level — relying on a single
    /// SaveChanges to commit deletes across many DbSets in the right order was never safe either.
    /// </remarks>
    private async Task ProcessDbSetAsync(
        DbContext dbContext,
        Type entityType,
        RetentionExecutor executor,
        int pageSize,
        Action<int> refExpired,
        Action<int> refAnonymized,
        Action<int> refDeleted,
        CancellationToken cancellationToken)
    {
        var reader = PagedReadCache.GetOrAdd(entityType, BuildPagedReader);

        var offset = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            var page = await reader(dbContext, offset, pageSize, cancellationToken).ConfigureAwait(false);
            if (page.Count == 0)
            {
                break;
            }

            _logger.LogDebug(
                "Evaluating retention for {EntityType} page offset={Offset} count={Count}",
                entityType.Name, offset, page.Count);

            var report = await executor.ExecuteAsync(
                page,
                GetRetentionReferenceDate,
                cancellationToken).ConfigureAwait(false);

            var anonymized = 0;
            var deleted = 0;
            foreach (var entry in report.Entries)
            {
                if (entry.Action == RetentionAction.DeletePending)
                {
                    dbContext.Remove(entry.Entity);
                    deleted++;
                }
                else if (entry.Action == RetentionAction.Anonymized)
                {
                    anonymized++;
                }
            }

            refExpired(report.Entries.Count);
            refAnonymized(anonymized);
            refDeleted(deleted);

            // Persist incremental progress between pages. If a later page fails, prior pages are
            // already durable instead of being lost on an in-memory ChangeTracker abort.
            if (dbContext.ChangeTracker.HasChanges())
            {
                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Error saving retention changes for {EntityType} at offset {Offset}",
                        entityType.Name, offset);
                    throw;
                }
            }

            if (page.Count < pageSize)
            {
                break;
            }

            offset += pageSize;
        }
    }

    private static Func<DbContext, int, int, CancellationToken, Task<List<object>>> BuildPagedReader(Type entityType)
    {
        // We build typed Skip/Take/ToListAsync invokers via reflection ONCE per entity type and
        // cache the resulting delegate. After the first cycle every read is direct generic-method
        // calls with no per-row reflection cost.
        var setMethod = typeof(DbContext).GetMethods()
            .First(m => m.Name == nameof(DbContext.Set) && m.IsGenericMethod && m.GetParameters().Length == 0)
            .MakeGenericMethod(entityType);

        var queryableType = typeof(IQueryable<>).MakeGenericType(entityType);

        var skip = typeof(Queryable).GetMethods()
            .First(m => m.Name == nameof(Queryable.Skip) && m.IsGenericMethod)
            .MakeGenericMethod(entityType);
        var take = typeof(Queryable).GetMethods()
            .First(m => m.Name == nameof(Queryable.Take) && m.IsGenericMethod && m.GetParameters()[1].ParameterType == typeof(int))
            .MakeGenericMethod(entityType);
        var asNoTracking = typeof(EntityFrameworkQueryableExtensions).GetMethods()
            .First(m => m.Name == nameof(EntityFrameworkQueryableExtensions.AsNoTracking) && m.IsGenericMethod)
            .MakeGenericMethod(entityType);
        var toListAsync = typeof(EntityFrameworkQueryableExtensions).GetMethods()
            .First(m => m.Name == nameof(EntityFrameworkQueryableExtensions.ToListAsync) && m.GetParameters().Length == 2)
            .MakeGenericMethod(entityType);

        return async (db, offset, count, ct) =>
        {
            var set = setMethod.Invoke(db, null);
            // Track-by-default would let us delete and persist via the same ChangeTracker; we
            // intentionally re-attach below for the delete path so memory pressure stays low.
            var tracked = asNoTracking.Invoke(null, [set]);
            var skipped = skip.Invoke(null, [tracked, offset]);
            var paged = take.Invoke(null, [skipped, count]);
            var task = (Task)toListAsync.Invoke(null, [paged, ct])!;
            await task.ConfigureAwait(false);

            var resultProperty = task.GetType().GetProperty("Result")!;
            var list = (System.Collections.IEnumerable)resultProperty.GetValue(task)!;

            var result = new List<object>(count);
            foreach (var item in list)
            {
                if (item is not null)
                {
                    // Re-attach so removed entities track correctly. EF Core's Attach makes the
                    // entity Unchanged; Remove then transitions it to Deleted on the next SaveChanges.
                    db.Attach(item);
                    result.Add(item);
                }
            }

            return result;
        };
    }

    private static DateTimeOffset GetRetentionReferenceDate(object entity)
    {
        var type = entity.GetType();
        var dateProperty = GetCachedDateProperty(type);

        // Caller (ProcessDbSetAsync) already filters by null, so this should always succeed.
        // If somehow it doesn't, returning MinValue causes the executor to treat the entity as
        // ancient — exposing the bug loudly via aggressive expiration in tests is preferable to
        // silently masking it with UtcNow (the previous behaviour).
        if (dateProperty is null)
        {
            return DateTimeOffset.MinValue;
        }

        var raw = dateProperty.GetValue(entity);
        return raw switch
        {
            DateTimeOffset dto => dto,
            DateTime dt => new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc), TimeSpan.Zero),
            _ => DateTimeOffset.MinValue,
        };
    }

    private static PropertyInfo? GetCachedDateProperty(Type type)
        => DatePropertyCache.GetOrAdd(type, static t => t.GetProperties()
            .FirstOrDefault(p =>
                (p.Name.Equals("CreatedAt", StringComparison.OrdinalIgnoreCase) ||
                 p.Name.Equals("CreatedDate", StringComparison.OrdinalIgnoreCase) ||
                 p.Name.Equals("DateCreated", StringComparison.OrdinalIgnoreCase)) &&
                (p.PropertyType == typeof(DateTime) ||
                 p.PropertyType == typeof(DateTime?) ||
                 p.PropertyType == typeof(DateTimeOffset) ||
                 p.PropertyType == typeof(DateTimeOffset?))));
}
