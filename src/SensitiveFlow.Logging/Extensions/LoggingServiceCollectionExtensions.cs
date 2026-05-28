using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SensitiveFlow.Audit.Extensions;
using SensitiveFlow.Core.Profiles;
using SensitiveFlow.Logging.Configuration;
using SensitiveFlow.Logging.Loggers;
using SensitiveFlow.Logging.Redaction;

namespace SensitiveFlow.Logging.Extensions;

/// <summary>
/// Extension methods for registering SensitiveFlow logging services.
/// </summary>
public static class LoggingServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="DefaultSensitiveValueRedactor"/> as <see cref="ISensitiveValueRedactor"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="marker">The redaction marker. Defaults to <see cref="SensitiveFlowDefaults.RedactedPlaceholder"/>.</param>
    public static IServiceCollection AddSensitiveFlowLogging(
        this IServiceCollection services,
        string marker = SensitiveFlowDefaults.RedactedPlaceholder)
        => services.AddSensitiveFlowLogging(options => options.RedactedPlaceholder = marker);

    /// <summary>
    /// Registers SensitiveFlow logging redaction and binds <see cref="SensitiveLoggingOptions"/>
    /// from the supplied configuration section.
    /// </summary>
    /// <example>
    /// <code>
    /// // appsettings.json
    /// // { "SensitiveFlow": { "Logging": { "RedactedPlaceholder": "[REDACTED]" } } }
    /// services.AddSensitiveFlowLogging(builder.Configuration.GetSection("SensitiveFlow:Logging"));
    /// </code>
    /// </example>
    public static IServiceCollection AddSensitiveFlowLogging(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return services.AddSensitiveFlowLogging(configuration.Bind);
    }

    /// <summary>
    /// Registers SensitiveFlow logging redaction with explicit options.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional logging-redaction configuration.</param>
    public static IServiceCollection AddSensitiveFlowLogging(
        this IServiceCollection services,
        Action<SensitiveLoggingOptions>? configure)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Idempotent: reuse the existing options instance across multiple registrations.
        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(SensitiveLoggingOptions));
        var options = existing?.ImplementationInstance as SensitiveLoggingOptions
            ?? new SensitiveLoggingOptions();
        configure?.Invoke(options);

        if (existing is null)
        {
            services.AddSingleton(options);
            // Expose IOptions<T> for callers that bind from IConfiguration.GetSection("SensitiveFlow:Logging")
            // — services.Configure<SensitiveLoggingOptions>(section) then registers under IOptions<> too.
            services.TryAddSingleton<Microsoft.Extensions.Options.IOptions<SensitiveLoggingOptions>>(
                _ => Microsoft.Extensions.Options.Options.Create(options));
        }
        // Fail-fast validator. Registered as TryAddEnumerable so multiple registrations from
        // different module boundaries don't multiply the validator instance.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<
            Microsoft.Extensions.Options.IValidateOptions<SensitiveLoggingOptions>,
            SensitiveLoggingOptionsValidator>());
        // Capture marker via factory so a redactor produced on first registration honours
        // any placeholder mutation made by a later configure callback.
        services.TryAddSingleton<ISensitiveValueRedactor>(sp =>
            new DefaultSensitiveValueRedactor(sp.GetRequiredService<SensitiveLoggingOptions>().RedactedPlaceholder));
        return services;
    }

    /// <summary>
    /// Registers SensitiveFlow redaction for an inner logging provider.
    /// </summary>
    /// <typeparam name="TProvider">The provider to wrap with <see cref="RedactingLoggerProvider"/>.</typeparam>
    /// <param name="builder">The logging builder.</param>
    /// <param name="marker">The redaction marker. Defaults to <see cref="SensitiveFlowDefaults.RedactedPlaceholder"/>.</param>
    public static ILoggingBuilder AddSensitiveFlowLogging<TProvider>(
        this ILoggingBuilder builder,
        string marker = SensitiveFlowDefaults.RedactedPlaceholder)
        where TProvider : class, ILoggerProvider
        => builder.AddSensitiveFlowLogging<TProvider>(options => options.RedactedPlaceholder = marker);

    /// <summary>
    /// Registers SensitiveFlow redaction for an inner logging provider with explicit options.
    /// </summary>
    /// <typeparam name="TProvider">The provider to wrap with <see cref="RedactingLoggerProvider"/>.</typeparam>
    /// <param name="builder">The logging builder.</param>
    /// <param name="configure">Optional logging-redaction configuration.</param>
    public static ILoggingBuilder AddSensitiveFlowLogging<TProvider>(
        this ILoggingBuilder builder,
        Action<SensitiveLoggingOptions>? configure)
        where TProvider : class, ILoggerProvider
    {
        builder.Services.AddSensitiveFlowLogging(configure);
        builder.Services.AddSingleton<ILoggerProvider>(sp =>
            new RedactingLoggerProvider(
                ActivatorUtilities.CreateInstance<TProvider>(sp),
                sp.GetRequiredService<ISensitiveValueRedactor>(),
                sp.GetRequiredService<SensitiveLoggingOptions>()));

        return builder;
    }

    /// <summary>Builder shortcut for <see cref="AddSensitiveFlowLogging(IServiceCollection, Action{SensitiveLoggingOptions})"/>.</summary>
    public static SensitiveFlowBuilder UseLoggingRedaction(
        this SensitiveFlowBuilder builder,
        Action<SensitiveLoggingOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSensitiveFlowLogging(options =>
        {
            options.Policies = builder.Options.Policies;
            configure?.Invoke(options);
        });
        return builder;
    }
}
