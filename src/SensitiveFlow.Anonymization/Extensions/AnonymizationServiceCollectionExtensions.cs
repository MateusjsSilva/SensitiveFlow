using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SensitiveFlow.Anonymization.Decorators;
using SensitiveFlow.Anonymization.Erasure;
using SensitiveFlow.Anonymization.Export;
using SensitiveFlow.Anonymization.Pseudonymizers;
using SensitiveFlow.Audit.Extensions;
using SensitiveFlow.Core.Interfaces;

namespace SensitiveFlow.Anonymization.Extensions;

/// <summary>
/// Extension methods for registering SensitiveFlow anonymization services.
/// </summary>
public static class AnonymizationServiceCollectionExtensions
{
    /// <summary>
    /// Registers a durable <see cref="ITokenStore"/> implementation.
    /// Does <b>not</b> register <see cref="IPseudonymizer"/> — call
    /// <see cref="AddTokenPseudonymizer"/> or <see cref="AddPseudonymizer{TPseudonymizer}"/>
    /// separately if you need reversible pseudonymization.
    /// </summary>
    /// <typeparam name="TStore">
    /// Your <see cref="ITokenStore"/> implementation backed by a durable sink
    /// (SQL, Redis, etc.).
    /// Token mappings must survive process restarts — losing them makes previously
    /// pseudonymized values irrecoverable.
    /// </typeparam>
    /// <example>
    /// <code>
    /// // Register the store and the pseudonymizer separately:
    /// builder.Services.AddTokenStore&lt;MyEfCoreTokenStore&gt;();
    /// builder.Services.AddTokenPseudonymizer();
    ///
    /// // Or use a different pseudonymizer:
    /// builder.Services.AddTokenStore&lt;MyEfCoreTokenStore&gt;();
    /// builder.Services.AddPseudonymizer&lt;HmacPseudonymizer&gt;();
    /// </code>
    /// </example>
    public static IServiceCollection AddTokenStore<TStore>(this IServiceCollection services)
        where TStore : class, ITokenStore
    {
        services.AddScoped<ITokenStore, TStore>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="TokenPseudonymizer"/> as the scoped <see cref="IPseudonymizer"/>.
    /// Requires an <see cref="ITokenStore"/> to already be registered.
    /// </summary>
    public static IServiceCollection AddTokenPseudonymizer(this IServiceCollection services)
    {
        // TryAdd: do not silently overwrite a user-registered IPseudonymizer (e.g. HmacPseudonymizer).
        // Callers who deliberately want to replace it should remove the prior registration first.
        services.TryAddScoped<IPseudonymizer, TokenPseudonymizer>();
        return services;
    }

    /// <summary>
    /// Registers a custom <see cref="IPseudonymizer"/> implementation.
    /// Use this when you want a non-default pseudonymizer (e.g. <c>HmacPseudonymizer</c>)
    /// instead of <see cref="TokenPseudonymizer"/>.
    /// </summary>
    /// <typeparam name="TPseudonymizer">Your <see cref="IPseudonymizer"/> implementation.</typeparam>
    public static IServiceCollection AddPseudonymizer<TPseudonymizer>(this IServiceCollection services)
        where TPseudonymizer : class, IPseudonymizer
    {
        // Explicit caller intent ("I want THIS pseudonymizer") → AddScoped, which replaces prior registrations.
        services.AddScoped<IPseudonymizer, TPseudonymizer>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="HmacPseudonymizer"/> as the singleton <see cref="IPseudonymizer"/>.
    /// Use when you need consistent, deterministic tokens without persisting a mapping table
    /// (e.g. join keys across systems that share the secret). Not reversible.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="secretKey">
    /// Secret key used for HMAC-SHA256. Must encode to at least 32 UTF-8 bytes. Store it in
    /// a secret manager (Azure Key Vault, AWS Secrets Manager, etc.) — losing or leaking it
    /// invalidates the entire token namespace.
    /// </param>
    public static IServiceCollection AddHmacPseudonymizer(
        this IServiceCollection services,
        string secretKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);
        // Factory form so the instance is constructed inside the container (allows future DI hooks);
        // explicit replacement because callers naming AddHmacPseudonymizer say "use this one".
        services.AddSingleton<IPseudonymizer>(_ => new HmacPseudonymizer(secretKey));
        return services;
    }

    /// <summary>Builder shortcut for <see cref="AddHmacPseudonymizer"/>. Registers a
    /// deterministic, non-reversible <see cref="HmacPseudonymizer"/> plus the rest of the
    /// anonymization service surface (erasure, export, validator).</summary>
    public static SensitiveFlowBuilder UseHmacPseudonymizer(
        this SensitiveFlowBuilder builder,
        string secretKey)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSensitiveFlowAnonymization();
        builder.Services.AddHmacPseudonymizer(secretKey);
        return builder;
    }

    /// <summary>
    /// Wraps the registered <see cref="ITokenStore"/> with <see cref="CachingTokenStore"/>
    /// to avoid repeated roundtrips for hot pseudonymization mappings.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional configuration callback for cache options.</param>
    /// <remarks>
    /// Call this <b>after</b> <see cref="AddTokenStore{TStore}"/>. The cache is in-process and
    /// stores original values in memory, so choose the size according to the application's
    /// memory exposure requirements.
    /// </remarks>
    public static IServiceCollection AddCachingTokenStore(
        this IServiceCollection services,
        Action<CachingTokenStoreOptions>? configure = null)
    {
        var options = new CachingTokenStoreOptions();
        configure?.Invoke(options);

        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(ITokenStore))
            ?? throw new InvalidOperationException(
                $"No {nameof(ITokenStore)} registration was found. Call AddTokenStore<T>() before AddCachingTokenStore().");

        services.Remove(existing);

        if (existing.ImplementationType is not null)
        {
            services.Add(new ServiceDescriptor(existing.ImplementationType, existing.ImplementationType, existing.Lifetime));
            services.Add(new ServiceDescriptor(typeof(ITokenStore),
                sp => new CachingTokenStore(
                    (ITokenStore)sp.GetRequiredService(existing.ImplementationType),
                    options),
                existing.Lifetime));
        }
        else if (existing.ImplementationFactory is not null)
        {
            var factory = existing.ImplementationFactory;
            services.Add(new ServiceDescriptor(typeof(ITokenStore),
                sp => new CachingTokenStore((ITokenStore)factory(sp), options),
                existing.Lifetime));
        }
        else if (existing.ImplementationInstance is ITokenStore instance)
        {
            services.AddSingleton<ITokenStore>(new CachingTokenStore(instance, options));
        }

        return services;
    }

    /// <summary>
    /// Registers <see cref="DataSubjectErasureService"/> with the default
    /// <see cref="RedactionErasureStrategy"/> so application code can satisfy "right to be
    /// forgotten" requests by overwriting annotated properties on an entity. Replace the
    /// strategy registration to customize the replacement value.
    /// </summary>
    public static IServiceCollection AddDataSubjectErasure(this IServiceCollection services)
    {
        services.TryAddSingleton<IErasureStrategy>(new RedactionErasureStrategy());
        services.TryAddSingleton<IDataSubjectErasureService, DataSubjectErasureService>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="DataSubjectExporter"/> as the singleton <see cref="IDataSubjectExporter"/>
    /// so application code can satisfy data-portability requests by extracting annotated
    /// properties from any entity into a portable dictionary.
    /// </summary>
    public static IServiceCollection AddDataSubjectExport(this IServiceCollection services)
    {
        services.TryAddSingleton<IDataSubjectExporter, DataSubjectExporter>();
        return services;
    }

    /// <summary>
    /// Aggregating registration for the SensitiveFlow.Anonymization package. Registers the
    /// erasure service, data-subject exporter, and the default validator/tracker singletons
    /// so callers can start using anonymization features without picking individual methods.
    /// </summary>
    /// <remarks>
    /// Does NOT register an <see cref="ITokenStore"/> or <see cref="IPseudonymizer"/> — those
    /// require a durable store choice and must be wired explicitly via
    /// <see cref="AddTokenStore{TStore}"/> and <see cref="AddTokenPseudonymizer"/>.
    /// </remarks>
    public static IServiceCollection AddSensitiveFlowAnonymization(this IServiceCollection services)
    {
        services.AddDataSubjectErasure();
        services.AddDataSubjectExport();

        services.TryAddSingleton<SensitiveFlow.Anonymization.Validation.AnonymizationValidator>(sp =>
            new SensitiveFlow.Anonymization.Validation.AnonymizationValidator(
                new SensitiveFlow.Anonymization.Validation.AnonymizationValidationOptions()));

        services.TryAddSingleton<SensitiveFlow.Anonymization.IncrementalExport.ExportDeltaTracker>();

        return services;
    }
}
