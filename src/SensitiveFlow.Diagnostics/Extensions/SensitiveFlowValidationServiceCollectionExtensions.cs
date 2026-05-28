using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SensitiveFlow.Audit.Extensions;
using SensitiveFlow.Core.Exceptions;
using SensitiveFlow.Core.Profiles;
using SensitiveFlow.Diagnostics.Validation;

namespace SensitiveFlow.Diagnostics.Extensions;

/// <summary>
/// Service registration helpers for SensitiveFlow configuration validation.
/// </summary>
public static class SensitiveFlowValidationServiceCollectionExtensions
{
    /// <summary>Registers startup validation options and validator services.</summary>
    public static IServiceCollection AddSensitiveFlowValidation(
        this IServiceCollection services,
        Action<SensitiveFlowValidationOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Idempotent: reuse the existing options instance so multiple module registrations layer
        // configuration onto the same object instead of replacing it.
        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(SensitiveFlowValidationOptions));
        var options = existing?.ImplementationInstance as SensitiveFlowValidationOptions
            ?? new SensitiveFlowValidationOptions();
        configure?.Invoke(options);

        if (existing is null)
        {
            services.AddSingleton(options);
            services.TryAddSingleton<Microsoft.Extensions.Options.IOptions<SensitiveFlowValidationOptions>>(
                _ => Microsoft.Extensions.Options.Options.Create(options));
        }
        services.TryAddSingleton<SensitiveFlowConfigurationValidator>();
        return services;
    }

    /// <summary>
    /// Registers startup validation options bound from the supplied configuration section.
    /// </summary>
    /// <example>
    /// <code>
    /// // appsettings.json
    /// // { "SensitiveFlow": { "Validation": { "RequireAuditStore": true, "FailOnError": true } } }
    /// services.AddSensitiveFlowValidation(builder.Configuration.GetSection("SensitiveFlow:Validation"));
    /// </code>
    /// </example>
    public static IServiceCollection AddSensitiveFlowValidation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return services.AddSensitiveFlowValidation(configuration.Bind);
    }

    /// <summary>
    /// Builder shortcut for <see cref="AddSensitiveFlowValidation(IServiceCollection, Action{SensitiveFlowValidationOptions})"/>. Enables startup
    /// configuration validation with the supplied options; if none are given, sensible
    /// defaults are used (requires audit store, fails on errors).
    /// </summary>
    public static SensitiveFlowBuilder UseStartupValidation(
        this SensitiveFlowBuilder builder,
        Action<SensitiveFlowValidationOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSensitiveFlowValidation(opts =>
        {
            opts.RequireAuditStore = true;
            opts.FailOnError = true;
            configure?.Invoke(opts);
        });
        return builder;
    }

    /// <summary>
    /// Runs SensitiveFlow startup validation from a built service provider.
    /// </summary>
    /// <remarks>
    /// When the resolved <see cref="SensitiveFlowValidationOptions.FailOnError"/> is <c>true</c>
    /// (the default), this throws <see cref="SensitiveFlowConfigurationException"/> on any
    /// <c>Error</c> diagnostic. Warnings never throw — they are returned via the report so
    /// the caller can log them.
    /// </remarks>
    public static SensitiveFlowConfigurationReport ValidateSensitiveFlow(this IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var options = services.GetService<SensitiveFlowValidationOptions>()
            ?? new SensitiveFlowValidationOptions
            {
                RequireAuditStore = true,
                RequireTokenStore = false,
                RequireJsonRedaction = false,
                RequireRetention = false,
            };

        var validator = services.GetService<SensitiveFlowConfigurationValidator>()
            ?? new SensitiveFlowConfigurationValidator(options);

        var report = validator.Validate(services);

        if (options.FailOnError && !report.IsValid)
        {
            var errors = report.Diagnostics
                .Where(d => d.Severity == SensitiveFlowDiagnosticSeverity.Error)
                .Select(d => $"  [{d.Code}] {d.Message}");

            var message =
                "SensitiveFlow startup validation failed with one or more errors:" +
                Environment.NewLine +
                string.Join(Environment.NewLine, errors) +
                Environment.NewLine +
                "Resolve them, or set SensitiveFlowValidationOptions.FailOnError = false to downgrade to warnings.";

            throw new SensitiveFlowConfigurationException(message, "SF-CONFIG-FAIL");
        }

        return report;
    }
}
