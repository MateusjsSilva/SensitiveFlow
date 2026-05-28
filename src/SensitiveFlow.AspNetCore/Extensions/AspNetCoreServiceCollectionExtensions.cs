using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SensitiveFlow.AspNetCore.Context;
using SensitiveFlow.AspNetCore.Diagnostics;
using SensitiveFlow.Audit.Extensions;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Diagnostics.Conflicts;

namespace SensitiveFlow.AspNetCore.Extensions;

/// <summary>
/// Extension methods for registering SensitiveFlow ASP.NET Core services.
/// </summary>
public static class AspNetCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="HttpAuditContext"/> as the scoped <see cref="IAuditContext"/>,
    /// backed by the HTTP context accessor.
    /// </summary>
    public static IServiceCollection AddSensitiveFlowAspNetCore(
        this IServiceCollection services,
        Action<SensitiveFlowAuditMiddlewareOptions>? configureMiddleware = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpContextAccessor();
        services.TryAddSingleton<SensitiveFlowAspNetCorePipelineDiagnostics>();
        services.TryAddSingleton<SensitiveFlowConflictReport>();
        // Register the startup filter only once. Multiple registrations would replay warnings N times.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IStartupFilter, SensitiveFlowConflictWarningStartupFilter>());

        // Idempotent options: resolve the existing instance (if any) so multiple registrations
        // accumulate into one shared options object, then re-run any new configure callback against it.
        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(SensitiveFlowAuditMiddlewareOptions));
        var middlewareOptions = existing?.ImplementationInstance as SensitiveFlowAuditMiddlewareOptions
            ?? new SensitiveFlowAuditMiddlewareOptions();
        configureMiddleware?.Invoke(middlewareOptions);

        if (existing is null)
        {
            services.AddSingleton(middlewareOptions);
            services.TryAddSingleton<Microsoft.Extensions.Options.IOptions<SensitiveFlowAuditMiddlewareOptions>>(
                _ => Microsoft.Extensions.Options.Options.Create(middlewareOptions));
        }

        // Replace any prior IAuditContext (e.g. NullAuditContext fallback from AddSensitiveFlowEFCore())
        // with the HTTP-aware implementation. We keep this as an unconditional Replace because the
        // semantics are explicit: calling AddSensitiveFlowAspNetCore says "I want the HTTP context".
        // Idempotency: calling twice yields the same final descriptor — both replace with the same factory.
        var auditContextDescriptor = ServiceDescriptor.Scoped<IAuditContext>(sp =>
            new HttpAuditContext(
                sp.GetRequiredService<IHttpContextAccessor>(),
                sp.GetRequiredService<SensitiveFlowAuditMiddlewareOptions>()));
        services.Replace(auditContextDescriptor);

        return services;
    }

    /// <summary>
    /// Adds the <see cref="SensitiveFlowAuditMiddleware"/> to the pipeline.
    /// Place this before authentication and authorization middleware so the IP token
    /// is available throughout the request.
    /// </summary>
    public static IApplicationBuilder UseSensitiveFlowAudit(this IApplicationBuilder app)
    {
        app.ApplicationServices
            .GetService<SensitiveFlowAspNetCorePipelineDiagnostics>()
            ?.MarkAuditMiddlewareRegistered();
        app.UseMiddleware<SensitiveFlowAuditMiddleware>();
        return app;
    }

    /// <summary>Builder shortcut for <see cref="AddSensitiveFlowAspNetCore"/>.</summary>
    public static SensitiveFlowBuilder UseAspNetCore(
        this SensitiveFlowBuilder builder,
        Action<SensitiveFlowAuditMiddlewareOptions>? configureMiddleware = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSensitiveFlowAspNetCore(configureMiddleware);
        return builder;
    }
}
