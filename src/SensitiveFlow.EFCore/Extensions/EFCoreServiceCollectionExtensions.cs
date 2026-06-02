using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.EFCore.BulkOperations;
using SensitiveFlow.EFCore.Context;
using SensitiveFlow.EFCore.Interceptors;

namespace SensitiveFlow.EFCore.Extensions;

/// <summary>
/// Extension methods for registering SensitiveFlow EF Core services.
/// </summary>
public static class EFCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="SensitiveDataAuditInterceptor"/> as singleton.
    /// <para>
    /// The interceptor is safe as singleton because it resolves <see cref="IAuditContext"/>
    /// and <see cref="IPseudonymizer"/> lazily from the active <see cref="DbContext"/>'s
    /// service provider on every <c>SaveChanges</c>, so request-scoped implementations
    /// (e.g. <c>HttpAuditContext</c>) flow through correctly.
    /// </para>
    /// <para>
    /// Registering as singleton avoids the captive-dependency deadlock that happens when
    /// <see cref="IDbContextFactory{TContext}"/> (singleton) and <see cref="DbContext"/>
    /// (scoped) are both registered against the same <c>TContext</c> — which is the
    /// natural setup when <c>EfCoreAuditStore</c> shares the application's DbContext.
    /// </para>
    /// <para>
    /// <see cref="IAuditContext"/> is registered as <see cref="NullAuditContext"/> only when
    /// no prior registration exists, so calling <c>AddSensitiveFlowAspNetCore()</c> before or
    /// after this method always wins.
    /// </para>
    /// </summary>
    public static IServiceCollection AddSensitiveFlowEFCore(this IServiceCollection services)
    {
        services.TryAddSingleton<IAuditContext>(NullAuditContext.Instance);
        services.AddSingleton(sp => new SensitiveDataAuditInterceptor(
            sp.GetRequiredService<IAuditStore>(),
            NullAuditContext.Instance));
        return services;
    }

    /// <summary>
    /// Attaches the <see cref="SensitiveDataAuditInterceptor"/> to the DbContext options.
    /// Use this inside <c>AddDbContext</c> to enable automatic audit trail for entities
    /// annotated with <c>[PersonalData]</c> or <c>[SensitiveData]</c>.
    /// </summary>
    /// <param name="optionsBuilder">The DbContext options builder.</param>
    /// <param name="serviceProvider">The application service provider.</param>
    /// <returns>The same options builder for chaining.</returns>
    /// <example>
    /// <code>
    /// services.AddSensitiveFlowEFCore();
    /// services.AddDbContext&lt;AppDbContext&gt;((sp, options) =&gt;
    ///     options
    ///         .UseSqlServer(connectionString)
    ///         .UseSensitiveFlowAudit(sp));
    /// </code>
    /// </example>
    public static DbContextOptionsBuilder UseSensitiveFlowAudit(
        this DbContextOptionsBuilder optionsBuilder,
        IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var interceptor = serviceProvider.GetRequiredService<SensitiveDataAuditInterceptor>();
        optionsBuilder.AddInterceptors(interceptor);
        return optionsBuilder;
    }

    /// <summary>
    /// Registers the bulk-operation guard plus the options it consumes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Add this alongside <see cref="AddSensitiveFlowEFCore"/> when the application uses
    /// <c>ExecuteUpdateAsync</c> or <c>ExecuteDeleteAsync</c>. The guard is registered as a
    /// singleton and must be attached to the <see cref="Microsoft.EntityFrameworkCore.DbContext"/>
    /// via <c>DbContextOptionsBuilder.AddInterceptors</c> — typical wire-up:
    /// <code>
    /// services.AddSensitiveBulkOperations();
    /// services.AddDbContext&lt;AppDbContext&gt;((sp, options) =&gt;
    ///     options.AddInterceptors(sp.GetRequiredService&lt;SensitiveBulkOperationsGuardInterceptor&gt;()));
    /// </code>
    /// </para>
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional configuration callback.</param>
    public static IServiceCollection AddSensitiveBulkOperations(
        this IServiceCollection services,
        Action<SensitiveBulkOperationsOptions>? configure = null)
    {
        var options = new SensitiveBulkOperationsOptions();
        configure?.Invoke(options);

        services.TryAddSingleton(options);
        services.TryAddSingleton<SensitiveBulkOperationsGuardInterceptor>();
        return services;
    }
}
