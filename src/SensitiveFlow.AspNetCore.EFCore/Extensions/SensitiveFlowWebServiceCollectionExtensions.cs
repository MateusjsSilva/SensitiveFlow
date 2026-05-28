using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SensitiveFlow.Audit.Decorators;
using SensitiveFlow.Diagnostics.Conflicts;
using SensitiveFlow.Audit.EFCore;
using SensitiveFlow.Audit.EFCore.Extensions;
using SensitiveFlow.Audit.EFCore.Outbox.Extensions;
using SensitiveFlow.Audit.Extensions;
using SensitiveFlow.Audit.Outbox;
using SensitiveFlow.Anonymization.Decorators;
using SensitiveFlow.Anonymization.Extensions;
using SensitiveFlow.AspNetCore.Extensions;
using SensitiveFlow.Core.Profiles;
using SensitiveFlow.Diagnostics.Extensions;
using SensitiveFlow.Diagnostics.Validation;
using SensitiveFlow.EFCore.Extensions;
using SensitiveFlow.HealthChecks.Extensions;
using SensitiveFlow.Json.Configuration;
using SensitiveFlow.Json.Enums;
using SensitiveFlow.Json.Extensions;
using SensitiveFlow.Logging.Configuration;
using SensitiveFlow.Logging.Extensions;
using SensitiveFlow.Logging.Loggers;
using SensitiveFlow.Logging.Redaction;
using SensitiveFlow.Retention.Extensions;
using SensitiveFlow.Retention.Services;
using SensitiveFlow.TokenStore.EFCore;
using SensitiveFlow.TokenStore.EFCore.Extensions;

namespace SensitiveFlow.AspNetCore.EFCore.Extensions;

/// <summary>
/// High-level DI extensions that compose the recommended ASP.NET Core + EF Core
/// SensitiveFlow stack with a single call.
/// </summary>
/// <remarks>
/// The granular extension methods (e.g. <c>AddEfCoreAuditStore</c>,
/// <c>AddSensitiveFlowEFCore</c>) continue to exist for advanced scenarios.
/// This composition layer is the official "happy path" for new adopters.
/// </remarks>
public static class SensitiveFlowWebServiceCollectionExtensions
{
    /// <summary>
    /// Registers the full recommended SensitiveFlow web stack.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configuration callback for the fluent builder.</param>
    /// <example>
    /// <code>
    /// builder.Services.AddSensitiveFlowWeb(options =>
    /// {
    ///     options.UseProfile(SensitiveFlowProfile.Balanced);
    ///     options.UseEfCoreStores(
    ///         audit => audit.UseSqlite(builder.Configuration.GetConnectionString("Audit")),
    ///         tokens => tokens.UseSqlite(builder.Configuration.GetConnectionString("Tokens")));
    ///     options.EnableJsonRedaction();
    ///     options.EnableLoggingRedaction();
    ///     options.EnableEfCoreAudit();
    ///     options.EnableAspNetCoreContext();
    ///     options.EnableValidation();
    ///     options.EnableHealthChecks();
    /// });
    /// </code>
    /// </example>
    public static IServiceCollection AddSensitiveFlowWeb(
        this IServiceCollection services,
        Action<SensitiveFlowWebOptions> configure)
        => AddSensitiveFlowWebCore(services, configuration: null, configure);

    /// <summary>
    /// One-line wire-up: registers the full SensitiveFlow web stack with the recommended defaults
    /// (Balanced profile, EF Core audit + token stores via the caller-supplied provider, JSON +
    /// logging redaction, EF Core interception, ASP.NET Core context, validation, health checks).
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configureAuditStore">
    /// Configures the audit store's <see cref="DbContextOptionsBuilder"/> — pass the EF Core
    /// provider extension the application uses (SqlServer, Sqlite, PostgreSQL, MySql, etc.).
    /// </param>
    /// <param name="configureTokenStore">
    /// Configures the token store's <see cref="DbContextOptionsBuilder"/>. Same provider choice
    /// as <paramref name="configureAuditStore"/> usually applies.
    /// </param>
    /// <param name="profile">Security profile. Defaults to <see cref="SensitiveFlowProfile.Balanced"/>.</param>
    /// <remarks>
    /// Apps that need finer control should call <see cref="AddSensitiveFlowWeb(IServiceCollection, Action{SensitiveFlowWebOptions})"/>
    /// directly and pick which features to enable. This helper is the "I just want safe defaults" path.
    /// </remarks>
    /// <example>
    /// <code>
    /// // Single line, any EF Core provider:
    /// builder.Services.AddSensitiveFlowQuickstart(
    ///     audit  => audit.UseSqlServer(builder.Configuration.GetConnectionString("Audit")),
    ///     tokens => tokens.UseSqlServer(builder.Configuration.GetConnectionString("Tokens")));
    /// </code>
    /// </example>
    public static IServiceCollection AddSensitiveFlowQuickstart(
        this IServiceCollection services,
        Action<DbContextOptionsBuilder> configureAuditStore,
        Action<DbContextOptionsBuilder> configureTokenStore,
        SensitiveFlowProfile profile = SensitiveFlowProfile.Balanced)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureAuditStore);
        ArgumentNullException.ThrowIfNull(configureTokenStore);

        return services.AddSensitiveFlowWeb(options =>
        {
            options.UseProfile(profile);
            options.UseEfCoreStores(configureAuditStore, configureTokenStore);
            options.EnableJsonRedaction();
            options.EnableLoggingRedaction();
            options.EnableEfCoreAudit();
            options.EnableAspNetCoreContext();
            options.EnableDataSubjectExport();
            options.EnableDataSubjectErasure();
            options.EnableValidation();
            options.EnableHealthChecks();
        });
    }

    /// <summary>
    /// Registers the full recommended SensitiveFlow web stack and pre-applies the security
    /// profile from the supplied configuration section before the fluent <paramref name="configure"/>
    /// callback runs.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">
    /// Section that maps to <see cref="SensitiveFlowWebOptions"/>. Currently honoured key:
    /// <c>Profile</c> (Strict | Balanced | Development | AuditOnly).
    /// </param>
    /// <param name="configure">Fluent configuration callback applied after binding.</param>
    /// <example>
    /// <code>
    /// // appsettings.json
    /// // { "SensitiveFlow": { "Profile": "Strict" } }
    /// builder.Services.AddSensitiveFlowWeb(builder.Configuration.GetSection("SensitiveFlow"), opt =>
    /// {
    ///     opt.UseEfCoreStores(...);
    ///     opt.EnableJsonRedaction();
    /// });
    /// </code>
    /// </example>
    public static IServiceCollection AddSensitiveFlowWeb(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<SensitiveFlowWebOptions> configure)
        => AddSensitiveFlowWebCore(services, configuration, configure);

    private static IServiceCollection AddSensitiveFlowWebCore(
        IServiceCollection services,
        IConfiguration? configuration,
        Action<SensitiveFlowWebOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        // Snapshot what the host already registered so we can report conflicts our TryAdd-based
        // extensions will silently skip. Detection lives in SensitiveFlow.Diagnostics so the
        // SF-DI-*** codes share a home with the SF-CONFIG-*** validator codes.
        var conflictReport = ResolveOrCreateConflictReport(services);
        SensitiveFlowConflictDetector.Detect(services, conflictReport);

        var options = new SensitiveFlowWebOptions();

        if (configuration is not null)
        {
            var profileValue = configuration["Profile"];
            if (!string.IsNullOrWhiteSpace(profileValue)
                && Enum.TryParse<SensitiveFlowProfile>(profileValue, ignoreCase: true, out var profile))
            {
                options.UseProfile(profile);
            }
        }

        configure(options);

        return services.AddSensitiveFlow(sf =>
        {
            sf.UseProfile(options.Profile);
            options.PoliciesConfigure?.Invoke(sf.Options);

            // Audit store first: downstream decorators depend on IAuditStore.
            if (options.AuditStoreEnabled)
            {
                if (options.AuditStoreOptionsAction is null)
                {
                    throw new InvalidOperationException("Audit store is enabled but no DbContext configuration was provided. Call UseEfCoreAuditStore(...).");
                }

                sf.UseEfCoreAuditStore(options.AuditStoreOptionsAction);
            }

            if (options.AuditStoreRetryEnabled)
            {
                sf.UseRetry(options.RetryConfigure);
            }

            if (options.DiagnosticsEnabled)
            {
                sf.Services.AddSensitiveFlowDiagnostics();
            }

            if (options.OutboxEnabled)
            {
                sf.Services.AddEfCoreAuditOutbox(options.OutboxConfigure);
            }

            if (options.TokenStoreEnabled)
            {
                if (options.TokenStoreOptionsAction is null)
                {
                    throw new InvalidOperationException("Token store is enabled but no DbContext configuration was provided. Call UseEfCoreTokenStore(...).");
                }

                sf.Services.AddEfCoreTokenStore(options.TokenStoreOptionsAction);
            }

            if (options.CachingTokenStoreEnabled)
            {
                sf.Services.AddCachingTokenStore(options.CachingTokenStoreConfigure);
            }

            if (options.DataSubjectExportEnabled)
            {
                sf.Services.AddDataSubjectExport();
            }

            if (options.DataSubjectErasureEnabled)
            {
                sf.Services.AddDataSubjectErasure();
            }

            if (options.LoggingRedactionEnabled)
            {
                AddLoggingRedaction(sf, options.LoggingConfigure);
            }

            if (options.EfCoreAuditEnabled && !options.AuditStoreEnabled)
            {
                sf.Services.AddSensitiveFlowEFCore();
            }

            if (options.AspNetCoreContextEnabled)
            {
                sf.UseAspNetCore();
            }

            if (options.JsonRedactionEnabled)
            {
                var jsonRedactionOptions = CreateJsonRedactionOptions(options.JsonRedactionConfigure, sf.Options);
                sf.UseJsonRedaction(json =>
                {
                    json.DefaultMode = jsonRedactionOptions.DefaultMode;
                    json.NonStringRedactionMode = jsonRedactionOptions.NonStringRedactionMode;
                    json.RedactedPlaceholder = jsonRedactionOptions.RedactedPlaceholder;
                    json.Policies = jsonRedactionOptions.Policies;
                    json.IncludeRedactionMetadata = jsonRedactionOptions.IncludeRedactionMetadata;
                    json.MaskingStrategies = jsonRedactionOptions.MaskingStrategies;
                    json.ContextResolver = jsonRedactionOptions.ContextResolver;
                    json.EnableLazyRedaction = jsonRedactionOptions.EnableLazyRedaction;
                    json.MetricsCollector = jsonRedactionOptions.MetricsCollector;
                });
                ConfigureAspNetCoreJsonRedaction(sf.Services, jsonRedactionOptions);
                // Endpoint filter available to opt-in callers via MapXxx().AddSensitiveFlowRedaction().
                // TryAdd so a host that already registered a custom variant wins.
                sf.Services.TryAddSingleton<EndpointFilters.SensitiveFlowRedactionEndpointFilter>();
            }

            if (options.RetentionEnabled)
            {
                sf.Services.AddRetention();
            }

            if (options.RetentionExecutorEnabled)
            {
                sf.Services.AddRetentionExecutor(options.RetentionExecutorConfigure);
            }

            if (options.ValidationEnabled)
            {
                if (options.ValidationConfigure is not null)
                {
                    sf.Services.AddSensitiveFlowValidation(options.ValidationConfigure);
                }
                else
                {
                    sf.Services.AddSensitiveFlowValidation(validation =>
                    {
                        validation.RequireAuditStore = options.AuditStoreEnabled;
                        validation.RequireTokenStore = options.TokenStoreEnabled;
                        validation.RequireJsonRedaction = options.JsonRedactionEnabled;
                        validation.RequireRetention = options.RetentionEnabled;
                    });
                }
            }

            if (options.HealthChecksEnabled)
            {
                var healthBuilder = sf.Services.AddSensitiveFlowHealthChecks();

                if (options.AuditStoreEnabled)
                {
                    healthBuilder.AddAuditStoreCheck();
                }

                if (options.TokenStoreEnabled)
                {
                    healthBuilder.AddTokenStoreCheck();
                }

                if (options.OutboxEnabled)
                {
                    healthBuilder.AddAuditOutboxCheck();
                }
            }
        });
    }

    /// <summary>
    /// Adds the SensitiveFlow audit middleware to the ASP.NET Core pipeline.
    /// Place this before authentication/authorization so the pseudonymized IP token
    /// is available throughout the request.
    /// </summary>
    public static IApplicationBuilder UseSensitiveFlow(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseSensitiveFlowAudit();
        return app;
    }

    /// <summary>
    /// Resolves the existing <see cref="SensitiveFlowConflictReport"/> singleton if the host
    /// already registered it, otherwise creates and registers one eagerly. Done eagerly here
    /// (instead of relying on <see cref="AspNetCoreServiceCollectionExtensions.AddSensitiveFlowAspNetCore"/>
    /// to register it later via TryAdd) so the conflict warnings flow even when the user
    /// disables <c>EnableAspNetCoreContext()</c>.
    /// </summary>
    private static SensitiveFlowConflictReport ResolveOrCreateConflictReport(IServiceCollection services)
    {
        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(SensitiveFlowConflictReport));
        if (existing?.ImplementationInstance is SensitiveFlowConflictReport report)
        {
            return report;
        }

        var instance = new SensitiveFlowConflictReport();
        if (existing is null)
        {
            services.AddSingleton(instance);
        }
        return instance;
    }

    private static void ConfigureAspNetCoreJsonRedaction(
        IServiceCollection services,
        JsonRedactionOptions redactionOptions)
    {
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.WithSensitiveDataRedaction(redactionOptions));

        services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
            options.JsonSerializerOptions.WithSensitiveDataRedaction(redactionOptions));
    }

    private static void AddLoggingRedaction(
        SensitiveFlowBuilder builder,
        Action<SensitiveLoggingOptions>? configure)
    {
        builder.UseLoggingRedaction(configure);
        WrapRegisteredLoggerProviders(builder.Services);
    }

    private static JsonRedactionOptions CreateJsonRedactionOptions(
        Action<JsonRedactionOptions>? configure,
        SensitiveFlowOptions sensitiveFlowOptions)
    {
        var jsonRedactionOptions = new JsonRedactionOptions
        {
            DefaultMode = JsonRedactionMode.Mask,
            Policies = sensitiveFlowOptions.Policies,
        };
        configure?.Invoke(jsonRedactionOptions);
        return jsonRedactionOptions;
    }

    private static void WrapRegisteredLoggerProviders(IServiceCollection services)
    {
        var providerDescriptors = services
            .Where(d => d.ServiceType == typeof(ILoggerProvider)
                        && d.ImplementationType != typeof(RedactingLoggerProvider))
            .ToList();

        foreach (var descriptor in providerDescriptors)
        {
            services.Remove(descriptor);
            services.Add(new ServiceDescriptor(
                typeof(ILoggerProvider),
                sp => new RedactingLoggerProvider(
                    CreateLoggerProvider(sp, descriptor),
                    sp.GetRequiredService<ISensitiveValueRedactor>(),
                    sp.GetRequiredService<SensitiveLoggingOptions>()),
                descriptor.Lifetime));
        }
    }

    /// <summary>
    /// Wraps every <see cref="ILoggerProvider"/> currently registered in the service collection with
    /// <see cref="RedactingLoggerProvider"/>. Call this AFTER any custom logging providers (Serilog,
    /// Application Insights, OpenTelemetry, etc.) are registered, so they all receive redaction.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The <see cref="AddSensitiveFlowWeb(IServiceCollection, Action{SensitiveFlowWebOptions})"/> composition wraps providers known at the time of its call.
    /// When the host adds providers after that point (for example <c>builder.Logging.AddSerilog()</c>
    /// called later in <c>Program.cs</c>), those providers are not redacted automatically. Use this
    /// method as a final step after all <c>AddLogging*</c> calls to ensure every provider is wrapped.
    /// </para>
    /// <para>
    /// Idempotent: providers already wrapped with <see cref="RedactingLoggerProvider"/> are skipped.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// builder.Services.AddSensitiveFlowWeb(opt => opt.EnableLoggingRedaction(...));
    /// builder.Logging.AddSerilog(...);
    /// builder.Services.WrapAllLoggerProvidersWithRedaction();
    /// </code>
    /// </example>
    public static IServiceCollection WrapAllLoggerProvidersWithRedaction(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        WrapRegisteredLoggerProviders(services);
        return services;
    }

    private static ILoggerProvider CreateLoggerProvider(IServiceProvider sp, ServiceDescriptor descriptor)
    {
        if (descriptor.ImplementationInstance is ILoggerProvider instance)
        {
            return instance;
        }

        if (descriptor.ImplementationFactory is not null)
        {
            return (ILoggerProvider)descriptor.ImplementationFactory(sp)!;
        }

        if (descriptor.ImplementationType is not null)
        {
            return (ILoggerProvider)ActivatorUtilities.CreateInstance(sp, descriptor.ImplementationType);
        }

        throw new InvalidOperationException("Unsupported ILoggerProvider registration.");
    }
}
