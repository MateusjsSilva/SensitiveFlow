using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace SensitiveFlow.AspNetCore.EFCore.EndpointFilters;

/// <summary>
/// Endpoint conventions that attach <see cref="SensitiveFlowRedactionEndpointFilter"/>.
/// </summary>
public static class EndpointFilterExtensions
{
    /// <summary>
    /// Adds <see cref="SensitiveFlowRedactionEndpointFilter"/> to every endpoint in
    /// <paramref name="endpoints"/>. Convenient for "redact everything" apps where the
    /// per-endpoint custom-options case is common.
    /// </summary>
    /// <remarks>
    /// The endpoint-wide JSON serializer pipeline configured by
    /// <c>SensitiveFlowWebOptions.EnableJsonRedaction()</c> already covers default
    /// <c>Results.Ok(obj)</c> responses. Use this convention when you also want to
    /// redact endpoints that build their own <see cref="System.Text.Json.JsonSerializerOptions"/>.
    /// </remarks>
    public static TBuilder AddSensitiveFlowRedaction<TBuilder>(this TBuilder endpoints)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        // The IEndpointConventionBuilder extension uses a factory because the generic-type variant
        // is only defined on RouteHandlerBuilder/RouteGroupBuilder. Resolving the filter from the
        // request-time IServiceProvider keeps it singleton-cached in DI.
        endpoints.AddEndpointFilterFactory((context, next) =>
        {
            return async invocationContext =>
            {
                var filter = invocationContext.HttpContext.RequestServices
                    .GetRequiredService<SensitiveFlowRedactionEndpointFilter>();
                return await filter.InvokeAsync(invocationContext, next);
            };
        });
        return endpoints;
    }
}
