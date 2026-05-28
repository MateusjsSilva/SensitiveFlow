using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using SensitiveFlow.Json.Configuration;
using SensitiveFlow.Json.Extensions;

namespace SensitiveFlow.AspNetCore.EFCore.EndpointFilters;

/// <summary>
/// Endpoint filter that re-serializes endpoint return values through a
/// <see cref="JsonSerializerOptions"/> instance configured with SensitiveFlow's
/// redaction modifier. Use this when an endpoint sidesteps the host
/// <see cref="JsonSerializerOptions"/> (for example, calling <c>Results.Json(value, customOptions)</c>
/// with a custom options instance) and you want redaction to apply anyway.
/// </summary>
/// <remarks>
/// <para>
/// The filter only rewrites results that expose their payload as
/// <see cref="IValueHttpResult{TValue}"/> (e.g. <see cref="Ok{TValue}"/>, <see cref="Created{TValue}"/>).
/// Other result types (raw <see cref="FileContentHttpResult"/>, <c>NoContent</c>, etc.) pass through unchanged.
/// </para>
/// <para>
/// The endpoint-wide JSON pipeline configured by <c>EnableJsonRedaction</c> already covers
/// the default <c>Results.Ok(obj)</c> path. This filter is the safety net for the per-endpoint
/// custom-options case — apply it where you suspect a divergent serializer pipeline.
/// </para>
/// </remarks>
public sealed class SensitiveFlowRedactionEndpointFilter : IEndpointFilter
{
    private readonly JsonSerializerOptions _redactingOptions;

    /// <summary>Initializes the filter with the configured redaction options.</summary>
    public SensitiveFlowRedactionEndpointFilter(IOptions<JsonRedactionOptions> redactionOptions)
    {
        ArgumentNullException.ThrowIfNull(redactionOptions);

        // Single shared options instance per filter registration. Options are immutable post-build,
        // so we configure once and reuse — building per-invocation would defeat the perf benefit
        // (TypeInfoResolver setup is the heavy step).
        _redactingOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        _redactingOptions.WithSensitiveDataRedaction(redactionOptions.Value);
    }

    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var result = await next(context);

        return result switch
        {
            // Wrap typed value results in a JSON response that uses our redacting options. Status
            // codes mirror the original result so the filter is transparent to clients.
            IValueHttpResult<object> typed => Results.Json(typed.Value, _redactingOptions, statusCode: ExtractStatusCode(typed)),
            _ => result,
        };
    }

    private static int? ExtractStatusCode(IValueHttpResult<object> result)
        => result is IStatusCodeHttpResult statusCoded ? statusCoded.StatusCode : null;
}
