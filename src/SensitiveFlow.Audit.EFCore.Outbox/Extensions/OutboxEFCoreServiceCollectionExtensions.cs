using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SensitiveFlow.Audit.Decorators;
using SensitiveFlow.Audit.EFCore;
using SensitiveFlow.Audit.EFCore.Outbox.Stores;
using SensitiveFlow.Audit.Outbox;
using SensitiveFlow.Core.Interfaces;

namespace SensitiveFlow.Audit.EFCore.Outbox.Extensions;

/// <summary>
/// DI extensions for the EF Core durable audit outbox.
/// </summary>
public static class OutboxEFCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="EfCoreAuditOutbox"/> as the durable <see cref="IDurableAuditOutbox"/>
    /// and wires it with <see cref="AuditOutboxDispatcher"/> for automatic background polling.
    /// </summary>
    /// <remarks>
    /// Call this <b>after</b> AddEfCoreAuditStore() or a similar audit store registration.
    /// The dedicated <see cref="AuditDbContext"/> store can save audit records and outbox
    /// entries together. Register the outbox before wrapping the EF Core store with other decorators.
    /// </remarks>
    public static IServiceCollection AddEfCoreAuditOutbox(
        this IServiceCollection services,
        Action<AuditOutboxDispatcherOptions>? configureDispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Register the durable outbox
        services.AddSingleton<IDurableAuditOutbox>(sp =>
            new EfCoreAuditOutbox(sp.GetRequiredService<IDbContextFactory<AuditDbContext>>()));

        services.AddSingleton<IAuditOutbox>(sp => (IAuditOutbox)sp.GetRequiredService<IDurableAuditOutbox>());

        DecorateAuditStoreWhenRegistered(services);

        // Register the dispatcher
        var dispatcherOptions = new AuditOutboxDispatcherOptions();
        configureDispatcher?.Invoke(dispatcherOptions);
        services.AddSingleton(dispatcherOptions);
        services.AddHostedService<AuditOutboxDispatcher>();

        return services;
    }

    private static void DecorateAuditStoreWhenRegistered(IServiceCollection services)
    {
        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(IAuditStore))
            ?? throw new InvalidOperationException(
                $"No {nameof(IAuditStore)} registration was found. " +
                "Call AddEfCoreAuditStore() (or another AddAuditStore<T>() variant) before AddEfCoreAuditOutbox(). " +
                "Without an underlying store the outbox decorator has nothing to wrap, and audit writes would silently bypass the outbox.");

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
                    (IAuditStore)factory(sp)!,
                    sp.GetRequiredService<IAuditOutbox>()),
                existing.Lifetime));
        }
        else if (existing.ImplementationInstance is IAuditStore instance)
        {
            services.AddSingleton<IAuditStore>(sp => new OutboxAuditStore(
                instance,
                sp.GetRequiredService<IAuditOutbox>()));
        }
    }
}
