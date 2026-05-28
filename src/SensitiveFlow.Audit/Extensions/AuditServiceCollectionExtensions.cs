using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SensitiveFlow.Audit.Decorators;
using SensitiveFlow.Audit.Implementations;
using SensitiveFlow.Audit.InMemory;
using SensitiveFlow.Audit.Outbox;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Profiles;

namespace SensitiveFlow.Audit.Extensions;

/// <summary>
/// Extension methods for registering audit services.
/// </summary>
public static class AuditServiceCollectionExtensions
{
    /// <summary>
    /// Registers core SensitiveFlow services. This is the foundational registration call when
    /// bootstrapping SensitiveFlow — all higher-level packages (Audit, EFCore, AspNetCore,
    /// Anonymization) build on top of it.
    /// </summary>
    /// <remarks>
    /// Currently a no-op marker method that exists to provide a uniform bootstrap entry point.
    /// Core attributes (<see cref="SensitiveFlow.Core.Attributes.PersonalDataAttribute"/>,
    /// <see cref="SensitiveFlow.Core.Attributes.SensitiveDataAttribute"/>, etc.) do not require
    /// DI registration — they are discovered by reflection at runtime by the audit interceptor.
    /// <para>
    /// Idempotent: calling more than once is safe.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddSensitiveFlowCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services;
    }

    /// <summary>
    /// Registers SensitiveFlow services through a fluent <see cref="SensitiveFlowBuilder"/>.
    /// Recommended entry point — keeps wiring in one place and uses the registration order
    /// each package expects. Each referenced SensitiveFlow package contributes extension
    /// methods on the builder (<c>UseEfCoreAuditStore</c>, <c>UseHashChaining</c>,
    /// <c>UseHmacPseudonymizer</c>, <c>UseStartupValidation</c>, …).
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddSensitiveFlow(sf =>
    /// {
    ///     sf.UseProfile(SensitiveFlowProfile.Strict);
    ///     sf.UseEfCoreAuditStore&lt;AppDbContext&gt;();
    ///     sf.UseHashChaining();
    ///     sf.UseHmacPseudonymizer(builder.Configuration["Audit:Secret"]!);
    ///     sf.UseStartupValidation();
    /// });
    /// </code>
    /// </example>
    public static IServiceCollection AddSensitiveFlow(
        this IServiceCollection services,
        Action<SensitiveFlowBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddSensitiveFlowCore();
        var options = SensitiveFlowBuilder.GetOrCreateOptions(services);
        var builder = new SensitiveFlowBuilder(services, options);
        configure(builder);
        return services;
    }

    /// <summary>
    /// Registers SensitiveFlow services and binds <see cref="SensitiveFlowOptions"/> from the
    /// supplied <see cref="IConfiguration"/> section before the fluent <paramref name="configure"/>
    /// callback runs.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">
    /// A section that maps to <see cref="SensitiveFlowOptions"/> (typically
    /// <c>builder.Configuration.GetSection("SensitiveFlow")</c>).
    /// </param>
    /// <param name="configure">Optional fluent configuration applied after binding.</param>
    /// <example>
    /// <code>
    /// // appsettings.json
    /// // { "SensitiveFlow": { "Profile": "Strict" } }
    /// builder.Services.AddSensitiveFlow(builder.Configuration.GetSection("SensitiveFlow"), sf =>
    /// {
    ///     sf.UseEfCoreAuditStore&lt;AppDbContext&gt;();
    /// });
    /// </code>
    /// </example>
    public static IServiceCollection AddSensitiveFlow(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<SensitiveFlowBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSensitiveFlowCore();
        var options = SensitiveFlowBuilder.GetOrCreateOptions(services);

        // Bind the Profile from configuration (other policy state is set programmatically).
        // Reading the value lets us call UseProfile() so the policy registry is populated.
        var profileValue = configuration["Profile"];
        if (!string.IsNullOrWhiteSpace(profileValue)
            && Enum.TryParse<SensitiveFlowProfile>(profileValue, ignoreCase: true, out var profile))
        {
            options.UseProfile(profile);
        }

        var builder = new SensitiveFlowBuilder(services, options);
        configure?.Invoke(builder);
        return services;
    }

    /// <summary>Builder shortcut for <see cref="AddAuditStore{TStore}"/>.</summary>
    public static SensitiveFlowBuilder UseAuditStore<TStore>(this SensitiveFlowBuilder builder)
        where TStore : class, IAuditStore
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddAuditStore<TStore>();
        return builder;
    }

    /// <summary>Builder shortcut for <see cref="AddAuditStoreRetry"/>. Wraps the registered
    /// <see cref="IAuditStore"/> with bounded exponential-backoff retries.</summary>
    public static SensitiveFlowBuilder UseRetry(
        this SensitiveFlowBuilder builder,
        Action<RetryingAuditStoreOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddAuditStoreRetry(configure);
        return builder;
    }

    /// <summary>Builder shortcut for <see cref="AddAuditHashChaining"/>. Wraps the registered
    /// <see cref="IAuditStore"/> with a SHA-256-linked chain for tamper detection.</summary>
    public static SensitiveFlowBuilder UseHashChaining(this SensitiveFlowBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddAuditHashChaining();
        return builder;
    }

    /// <summary>Builder shortcut for <see cref="AddBufferedAuditStore"/>. Wraps the registered
    /// store with an in-process buffer flushed by a background worker.</summary>
    public static SensitiveFlowBuilder UseBuffer(
        this SensitiveFlowBuilder builder,
        Action<BufferedAuditStoreOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddBufferedAuditStore(configure);
        return builder;
    }

    /// <summary>
    /// Registers a custom <see cref="IAuditStore"/> implementation as scoped.
    /// </summary>
    /// <typeparam name="TStore">
    /// Your <see cref="IAuditStore"/> implementation backed by a durable sink
    /// (SQL via EF Core, MongoDB, Azure Table Storage, etc.).
    /// Audit records must survive process restarts — an in-memory store is not suitable for production.
    /// </typeparam>
    /// <example>
    /// <code>
    /// // SQL via EF Core (dedicated AuditDbContext — preferred):
    /// builder.Services.AddEfCoreAuditStore(opt =>
    ///     opt.UseSqlite(builder.Configuration.GetConnectionString("Audit")));
    ///
    /// // SQL via EF Core (user-owned DbContext that maps AuditRecordEntity):
    /// builder.Services.AddEfCoreAuditStore&lt;MyAppDbContext&gt;();
    ///
    /// // Custom store (any sink):
    /// builder.Services.AddAuditStore&lt;MyCustomAuditStore&gt;();
    /// </code>
    /// </example>
    public static IServiceCollection AddAuditStore<TStore>(this IServiceCollection services)
        where TStore : class, IAuditStore
    {
        services.AddScoped<IAuditStore, TStore>();
        return services;
    }

    /// <summary>
    /// Wraps the registered <see cref="IAuditStore"/> with <see cref="RetryingAuditStore"/>
    /// so transient append failures (lock contention, network blip) are retried with bounded
    /// exponential backoff before bubbling out to <c>SaveChanges</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional configuration callback for retry options.</param>
    /// <remarks>
    /// Call this <b>after</b> <see cref="AddAuditStore{TStore}"/>. The original registration is
    /// replaced — only the retrying decorator is resolved as <see cref="IAuditStore"/>.
    /// </remarks>
    public static IServiceCollection AddAuditStoreRetry(
        this IServiceCollection services,
        Action<RetryingAuditStoreOptions>? configure = null)
    {
        var options = new RetryingAuditStoreOptions();
        configure?.Invoke(options);

        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(IAuditStore))
            ?? throw new InvalidOperationException(
                $"No {nameof(IAuditStore)} registration was found. Call AddAuditStore<T>() before AddAuditStoreRetry().");

        services.Remove(existing);

        // Re-register the inner store under its own concrete type so the decorator can resolve it.
        // Preserve the inner store's original lifetime so the decorator does not
        // accidentally capture a Singleton inside a Scoped wrapper (or vice-versa),
        // which would trigger DI captive-dependency validation errors.
        if (existing.ImplementationType is not null)
        {
            services.Add(new ServiceDescriptor(existing.ImplementationType, existing.ImplementationType, existing.Lifetime));
            services.Add(new ServiceDescriptor(typeof(IAuditStore),
                sp => new RetryingAuditStore(
                    (IAuditStore)sp.GetRequiredService(existing.ImplementationType),
                    options,
                    sp.GetService<ILogger<RetryingAuditStore>>()),
                existing.Lifetime));
        }
        else if (existing.ImplementationFactory is not null)
        {
            var factory = existing.ImplementationFactory;
            services.Add(new ServiceDescriptor(typeof(IAuditStore),
                sp => new RetryingAuditStore(
                    (IAuditStore)factory(sp),
                    options,
                    sp.GetService<ILogger<RetryingAuditStore>>()),
                existing.Lifetime));
        }
        else if (existing.ImplementationInstance is IAuditStore instance)
        {
            services.AddSingleton<IAuditStore>(new RetryingAuditStore(
                instance,
                options,
                logger: null));
        }

        return services;
    }

    /// <summary>
    /// Wraps the registered <see cref="IAuditStore"/> with <see cref="BufferedAuditStore"/>
    /// so append calls enqueue records into a bounded in-process buffer and a background
    /// worker flushes them to the durable store.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional configuration callback for buffer options.</param>
    /// <remarks>
    /// Call this <b>after</b> <see cref="AddAuditStore{TStore}"/>. The original registration is
    /// replaced. Because records are accepted before the durable write completes, a process crash
    /// can lose records that are still in memory.
    /// </remarks>
    public static IServiceCollection AddBufferedAuditStore(
        this IServiceCollection services,
        Action<BufferedAuditStoreOptions>? configure = null)
    {
        var options = new BufferedAuditStoreOptions();
        configure?.Invoke(options);

        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(IAuditStore))
            ?? throw new InvalidOperationException(
                $"No {nameof(IAuditStore)} registration was found. Call AddAuditStore<T>() before AddBufferedAuditStore().");

        if (existing.Lifetime != ServiceLifetime.Singleton)
        {
            throw new InvalidOperationException(
                $"{nameof(AddBufferedAuditStore)} requires a Singleton {nameof(IAuditStore)} registration because the buffer owns a background worker. " +
                "Use AddEfCoreAuditStore(...) or register a Singleton store before adding the buffered decorator.");
        }

        services.Remove(existing);

        if (existing.ImplementationType is not null)
        {
            services.Add(new ServiceDescriptor(existing.ImplementationType, existing.ImplementationType, existing.Lifetime));
            services.Add(new ServiceDescriptor(typeof(IAuditStore),
                sp => new BufferedAuditStore(
                    (IAuditStore)sp.GetRequiredService(existing.ImplementationType),
                    options,
                    sp.GetService<ILogger<BufferedAuditStore>>()),
                existing.Lifetime));
        }
        else if (existing.ImplementationFactory is not null)
        {
            var factory = existing.ImplementationFactory;
            services.Add(new ServiceDescriptor(typeof(IAuditStore),
                sp => new BufferedAuditStore(
                    (IAuditStore)factory(sp),
                    options,
                    sp.GetService<ILogger<BufferedAuditStore>>()),
                existing.Lifetime));
        }
        else if (existing.ImplementationInstance is IAuditStore instance)
        {
            services.AddSingleton<IAuditStore>(new BufferedAuditStore(
                instance,
                options,
                logger: null));
        }

        return services;
    }

    /// <summary>
    /// Wraps the registered <see cref="IAuditStore"/> with <see cref="HashChainingAuditStore"/>
    /// so every appended record carries a SHA-256 hash chained to the previous record. Enables
    /// tamper-evident audit trails verifiable via <see cref="SensitiveFlow.Core.Integrity.AuditRecordIntegrityHelper"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <remarks>
    /// <para>
    /// Call this <b>after</b> <see cref="AddAuditStore{TStore}"/> (or any other registration of
    /// <see cref="IAuditStore"/>). The original registration is replaced — only the
    /// hash-chaining decorator is resolved as <see cref="IAuditStore"/>.
    /// </para>
    /// <para>
    /// The chain head is lazy-loaded from the inner store on first append, so the chain
    /// survives process restarts. Appends are serialized through a semaphore because the
    /// chain is inherently sequential. For high-throughput scenarios, consider sharding by
    /// <c>DataSubjectId</c> across multiple stores.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddAuditHashChaining(this IServiceCollection services)
    {
        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(IAuditStore))
            ?? throw new InvalidOperationException(
                $"No {nameof(IAuditStore)} registration was found. Call AddAuditStore<T>() before AddAuditHashChaining().");

        services.Remove(existing);

        if (existing.ImplementationType is not null)
        {
            services.Add(new ServiceDescriptor(existing.ImplementationType, existing.ImplementationType, existing.Lifetime));
            services.Add(new ServiceDescriptor(typeof(IAuditStore),
                sp => new HashChainingAuditStore((IAuditStore)sp.GetRequiredService(existing.ImplementationType)),
                existing.Lifetime));
        }
        else if (existing.ImplementationFactory is not null)
        {
            var factory = existing.ImplementationFactory;
            services.Add(new ServiceDescriptor(typeof(IAuditStore),
                sp => new HashChainingAuditStore((IAuditStore)factory(sp)),
                existing.Lifetime));
        }
        else if (existing.ImplementationInstance is IAuditStore instance)
        {
            services.AddSingleton<IAuditStore>(new HashChainingAuditStore(instance));
        }

        return services;
    }

    /// <summary>
    /// Registers an in-memory audit outbox and wraps the registered
    /// <see cref="IAuditStore"/> with <see cref="OutboxAuditStore"/>.
    /// </summary>
    /// <remarks>
    /// The in-memory outbox is intended for tests and local development. Production
    /// systems should provide a durable <see cref="IAuditOutbox"/> implementation
    /// and call <see cref="AddAuditOutbox{TOutbox}"/>.
    /// </remarks>
    [Obsolete("In-memory audit outbox is for tests/local development only. Use AddEfCoreAuditOutbox() or AddAuditOutbox<TOutbox>() for durable production delivery.", error: false)]
    public static IServiceCollection AddInMemoryAuditOutbox(this IServiceCollection services)
    {
        services.AddSingleton<IAuditOutboxSerializer, JsonAuditOutboxSerializer>();
        services.AddSingleton<InMemoryAuditOutbox>();
        services.AddSingleton<IAuditOutbox>(sp => sp.GetRequiredService<InMemoryAuditOutbox>());
        return services.AddAuditOutboxDecorator();
    }

    /// <summary>
    /// Registers a custom durable audit outbox and wraps the registered
    /// <see cref="IAuditStore"/> with <see cref="OutboxAuditStore"/>.
    /// </summary>
    public static IServiceCollection AddAuditOutbox<TOutbox>(this IServiceCollection services)
        where TOutbox : class, IAuditOutbox
    {
        services.AddSingleton<IAuditOutboxSerializer, JsonAuditOutboxSerializer>();
        services.AddSingleton<IAuditOutbox, TOutbox>();
        return services.AddAuditOutboxDecorator();
    }

    /// <summary>
    /// Registers the hosted durable audit outbox dispatcher.
    /// </summary>
    public static IServiceCollection AddAuditOutboxDispatcher(
        this IServiceCollection services,
        Action<AuditOutboxDispatcherOptions>? configure = null)
    {
        var options = new AuditOutboxDispatcherOptions();
        configure?.Invoke(options);

        services.AddSingleton(options);
        services.AddHostedService<AuditOutboxDispatcher>();
        return services;
    }

    private static IServiceCollection AddAuditOutboxDecorator(this IServiceCollection services)
    {
        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(IAuditStore))
            ?? throw new InvalidOperationException(
                $"No {nameof(IAuditStore)} registration was found. Register an audit store before adding an audit outbox.");

        services.Remove(existing);

        if (existing.ImplementationType is not null)
        {
            services.Add(new ServiceDescriptor(existing.ImplementationType, existing.ImplementationType, existing.Lifetime));
            services.Add(new ServiceDescriptor(typeof(IAuditStore),
                sp => new OutboxAuditStore(
                    (IAuditStore)sp.GetRequiredService(existing.ImplementationType),
                    sp.GetRequiredService<IAuditOutbox>()),
                existing.Lifetime));
        }
        else if (existing.ImplementationFactory is not null)
        {
            var factory = existing.ImplementationFactory;
            services.Add(new ServiceDescriptor(typeof(IAuditStore),
                sp => new OutboxAuditStore(
                    (IAuditStore)factory(sp),
                    sp.GetRequiredService<IAuditOutbox>()),
                existing.Lifetime));
        }
        else if (existing.ImplementationInstance is IAuditStore instance)
        {
            services.AddSingleton<IAuditStore>(sp => new OutboxAuditStore(
                instance,
                sp.GetRequiredService<IAuditOutbox>()));
        }

        return services;
    }

    /// <summary>
    /// Registers basic audit export service (CSV, JSON).
    /// For Parquet support, use a specialized implementation with external dependencies.
    /// </summary>
    public static IServiceCollection AddAuditExporter(
        this IServiceCollection services)
    {
        services.AddScoped<IAuditExporter, BasicAuditExporter>();
        return services;
    }

    /// <summary>
    /// Registers in-memory full-text search index for audit records.
    /// Suitable for testing and small datasets. For production, use Elasticsearch or similar.
    /// </summary>
    public static IServiceCollection AddInMemoryAuditSearchIndex(
        this IServiceCollection services)
    {
        services.AddSingleton<IAuditSearchIndex, InMemoryAuditSearchIndex>();
        return services;
    }

    /// <summary>
    /// Registers custom audit search index implementation.
    /// </summary>
    public static IServiceCollection AddAuditSearchIndex<TSearchIndex>(
        this IServiceCollection services)
        where TSearchIndex : class, IAuditSearchIndex
    {
        services.AddSingleton<IAuditSearchIndex, TSearchIndex>();
        return services;
    }

    /// <summary>
    /// Registers basic anomaly detection policy with built-in rules for:
    /// - Bulk deletes (>50 records per entity)
    /// - Multiple IPs per subject (>3 different IPs)
    /// - Access after deletion
    /// </summary>
    public static IServiceCollection AddAuditAlertingPolicy(
        this IServiceCollection services)
    {
        services.AddScoped(sp => new BasicAuditAlertingPolicy(sp.GetRequiredService<IAuditStore>()));
        services.AddScoped<IAuditAlertingPolicy>(sp => sp.GetRequiredService<BasicAuditAlertingPolicy>());
        return services;
    }

    /// <summary>
    /// Registers custom audit alerting policy implementation.
    /// </summary>
    public static IServiceCollection AddAuditAlertingPolicy<TPolicy>(
        this IServiceCollection services)
        where TPolicy : class, IAuditAlertingPolicy
    {
        services.AddScoped<IAuditAlertingPolicy, TPolicy>();
        return services;
    }

    /// <summary>
    /// Registers anonymization workflow service (requires IAuditStore to be registered).
    /// </summary>
    public static IServiceCollection AddAnonymizationWorkflow<TWorkflow>(
        this IServiceCollection services)
        where TWorkflow : class, IAnonymizationWorkflow
    {
        services.AddScoped<IAnonymizationWorkflow, TWorkflow>();
        return services;
    }
}
