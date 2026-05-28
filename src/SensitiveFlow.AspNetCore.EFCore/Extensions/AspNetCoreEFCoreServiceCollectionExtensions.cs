using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SensitiveFlow.AspNetCore.EFCore.DtoMapping;
using SensitiveFlow.AspNetCore.EFCore.PerformanceMetrics;
using SensitiveFlow.AspNetCore.EFCore.RoleBasedRedaction;

namespace SensitiveFlow.AspNetCore.EFCore.Extensions;

/// <summary>
/// Extension methods for registering SensitiveFlow AspNetCore.EFCore services.
/// </summary>
public static class AspNetCoreEFCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers DTO mapping services for automatic entity-to-DTO conversion.
    /// </summary>
    public static IServiceCollection AddSensitiveFlowDtoMapping(
        this IServiceCollection services,
        Action<DtoMappingOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = GetOrCreateSingletonInstance<DtoMappingOptions>(services);
        configure?.Invoke(options);

        services.TryAddSingleton<DtoMapper>();

        return services;
    }

    /// <summary>
    /// Registers role-based redaction configuration.
    /// </summary>
    public static IServiceCollection AddSensitiveFlowRoleBasedRedaction(
        this IServiceCollection services,
        Action<RoleBasedRedactionOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = GetOrCreateSingletonInstance<RoleBasedRedactionOptions>(services);
        configure?.Invoke(options);

        return services;
    }

    /// <summary>
    /// Registers performance metrics collection for redaction operations.
    /// </summary>
    public static IServiceCollection AddSensitiveFlowRedactionMetrics(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<RedactionMetricsCollector>();

        return services;
    }

    /// <summary>
    /// Resolves an existing singleton-instance options registration for <typeparamref name="T"/>,
    /// or creates one and registers it. Makes the parent <c>Add*</c> call idempotent so multi-module
    /// composition does not produce duplicate option singletons.
    /// </summary>
    private static T GetOrCreateSingletonInstance<T>(IServiceCollection services) where T : class, new()
    {
        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(T));
        if (existing?.ImplementationInstance is T existingInstance)
        {
            return existingInstance;
        }

        var options = new T();
        services.AddSingleton(options);
        return options;
    }
}
