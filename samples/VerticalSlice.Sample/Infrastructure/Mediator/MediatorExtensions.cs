using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace VerticalSlice.Sample.Infrastructure.Mediator;

/// <summary>DI helpers for the in-house mediator.</summary>
public static class MediatorExtensions
{
    /// <summary>
    /// Registers the mediator and scans <paramref name="assembly"/> for closed
    /// <see cref="IRequestHandler{TRequest, TResponse}"/> implementations.
    /// Adding a new feature folder requires zero Program.cs changes.
    /// </summary>
    public static IServiceCollection AddFeatureMediator(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        services.AddScoped<IMediator, Mediator>();

        foreach (var type in assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface)
            {
                continue;
            }

            foreach (var implemented in type.GetInterfaces())
            {
                if (implemented.IsGenericType
                    && implemented.GetGenericTypeDefinition() == typeof(IRequestHandler<,>))
                {
                    services.AddScoped(implemented, type);
                }
            }
        }

        return services;
    }
}
