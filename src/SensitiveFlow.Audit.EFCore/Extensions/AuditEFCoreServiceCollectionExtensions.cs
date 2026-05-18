using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SensitiveFlow.Audit.EFCore.Maintenance;
using SensitiveFlow.Audit.EFCore.Stores;
using SensitiveFlow.Audit.Extensions;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.EFCore.Extensions;

namespace SensitiveFlow.Audit.EFCore.Extensions;

/// <summary>DI extensions for the EF Core audit store.</summary>
public static class AuditEFCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="EfCoreAuditStore{TContext}"/> as the durable <see cref="IAuditStore"/>
    /// implementation, backed by a dedicated <see cref="AuditDbContext"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="optionsAction">Configures <see cref="DbContextOptionsBuilder"/> (provider, connection, etc.).</param>
    /// <example>
    /// <code>
    /// builder.Services.AddEfCoreAuditStore(opt =>
    ///     opt.UseSqlite(builder.Configuration.GetConnectionString("Audit")));
    /// </code>
    /// </example>
    public static IServiceCollection AddEfCoreAuditStore(
        this IServiceCollection services,
        Action<DbContextOptionsBuilder> optionsAction)
    {
        ArgumentNullException.ThrowIfNull(optionsAction);

        services.AddDbContextFactory<AuditDbContext>(optionsAction);
        services.AddSingleton<IAuditStore>(sp =>
            new EfCoreAuditStore<AuditDbContext>(
                sp.GetRequiredService<IDbContextFactory<AuditDbContext>>,
                static ctx => ctx.AuditRecords));
        services.TryAddSingleton<IAuditLogRetention>(sp => new AuditLogRetention<AuditDbContext>(
            sp.GetRequiredService<IDbContextFactory<AuditDbContext>>(),
            static ctx => ctx.AuditRecords));

        return services;
    }

    /// <summary>
    /// Registers <see cref="EfCoreAuditStore{TContext}"/> against an existing user-owned
    /// <typeparamref name="TContext"/> that already has the <c>AuditRecordEntity</c> mapped.
    /// </summary>
    public static IServiceCollection AddEfCoreAuditStore<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        // Pass a Func — deferred resolution. Resolving IDbContextFactory<TContext> eagerly
        // here forces EF to build DbContextOptions<TContext>, which (when AddDbContext is
        // also registered on the same TContext) runs the user's options action and recurses
        // back into the singleton interceptor that depends on this very store → deadlock.
        services.AddSingleton<IAuditStore>(sp =>
            new EfCoreAuditStore<TContext>(
                sp.GetRequiredService<IDbContextFactory<TContext>>));
        services.TryAddSingleton<IAuditLogRetention>(sp => new AuditLogRetention<TContext>(
            sp.GetRequiredService<IDbContextFactory<TContext>>()));
        return services;
    }

    /// <summary>
    /// Builder shortcut for <see cref="AddEfCoreAuditStore{TContext}"/>. Use when the
    /// application's <typeparamref name="TContext"/> already maps <c>AuditRecordEntity</c>.
    /// Also registers <c>SensitiveDataAuditInterceptor</c> via
    /// <see cref="EFCoreServiceCollectionExtensions.AddSensitiveFlowEFCore"/> so the
    /// interceptor and store come as a pair.
    /// </summary>
    public static SensitiveFlowBuilder UseEfCoreAuditStore<TContext>(this SensitiveFlowBuilder builder)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSensitiveFlowEFCore();
        builder.Services.AddEfCoreAuditStore<TContext>();
        return builder;
    }

    /// <summary>
    /// Builder shortcut for <see cref="AddEfCoreAuditStore(IServiceCollection, Action{DbContextOptionsBuilder})"/>.
    /// Use when audit records should live in their own <c>AuditDbContext</c>.
    /// Also registers <c>SensitiveDataAuditInterceptor</c> via
    /// <see cref="EFCoreServiceCollectionExtensions.AddSensitiveFlowEFCore"/>.
    /// </summary>
    public static SensitiveFlowBuilder UseEfCoreAuditStore(
        this SensitiveFlowBuilder builder,
        Action<DbContextOptionsBuilder> optionsAction)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(optionsAction);
        builder.Services.AddSensitiveFlowEFCore();
        builder.Services.AddEfCoreAuditStore(optionsAction);
        return builder;
    }
}
