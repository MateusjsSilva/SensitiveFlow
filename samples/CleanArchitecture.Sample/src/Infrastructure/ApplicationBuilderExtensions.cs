using Microsoft.AspNetCore.Builder;
using SensitiveFlow.AspNetCore.EFCore.Extensions;

namespace CleanArchitecture.Sample.Infrastructure;

/// <summary>
/// Pipeline-side composition exposed by the Infrastructure layer so the Api project
/// can wire SensitiveFlow's middleware without taking a direct dependency on the
/// library.
/// </summary>
public static class ApplicationBuilderExtensions
{
    /// <summary>Adds the SensitiveFlow audit middleware to the request pipeline.</summary>
    public static IApplicationBuilder UseInfrastructure(this IApplicationBuilder app)
    {
        app.UseSensitiveFlow();
        return app;
    }
}
