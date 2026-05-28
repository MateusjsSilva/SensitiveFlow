using System.Reflection;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace VerticalSlice.Sample.Infrastructure.Endpoints;

public static class EndpointExtensions
{
    /// <summary>Registers every <see cref="IEndpoint"/> implementation in the assembly.</summary>
    public static IServiceCollection AddFeatureEndpoints(this IServiceCollection services, Assembly assembly)
    {
        foreach (var type in assembly.GetTypes())
        {
            if (!type.IsAbstract && !type.IsInterface && typeof(IEndpoint).IsAssignableFrom(type))
            {
                services.AddSingleton(typeof(IEndpoint), type);
            }
        }
        return services;
    }

    /// <summary>Maps every registered <see cref="IEndpoint"/>. Call after app.Build().</summary>
    public static IEndpointRouteBuilder MapFeatureEndpoints(this IEndpointRouteBuilder routes)
    {
        var endpoints = routes.ServiceProvider.GetServices<IEndpoint>();
        foreach (var endpoint in endpoints)
        {
            endpoint.MapEndpoint(routes);
        }
        return routes;
    }
}
