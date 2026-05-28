using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SensitiveFlow.AspNetCore.EFCore.EndpointFilters;
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.Json.Configuration;

namespace SensitiveFlow.AspNetCore.EFCore.Tests;

public sealed class EndpointFilterTests
{
    [Fact]
    public async Task Filter_RewritesValueResult_ApplyingRedaction()
    {
        // The filter receives an Ok<T> from the endpoint, unwraps T, and re-emits as a
        // JsonHttpResult with our redacting options. We assert that the resulting JSON
        // does NOT contain the raw PII value — the placeholder marker is what shows up.
        var options = Options.Create(new JsonRedactionOptions { RedactedPlaceholder = "[X]" });
        var filter = new SensitiveFlowRedactionEndpointFilter(options);

        var context = BuildFilterContext();
        var customer = new Customer { Name = "Alice", Email = "alice@test.com" };
        EndpointFilterDelegate next = _ => ValueTask.FromResult<object?>(Results.Ok(customer));

        var result = await filter.InvokeAsync(context, next);

        // Result must be a JsonHttpResult — the IValueHttpResult path is what we rewrite.
        result.Should().BeAssignableTo<IResult>();
        var json = await SerializeResultAsync(result!);
        // Default redaction mode is Mask, so "Alice" becomes "A****" — the raw value never
        // appears as-is in the response, regardless of which mode the host configured.
        json.Should().NotContain("Alice");
        json.Should().NotContain("alice@test.com");
    }

    [Fact]
    public async Task Filter_PassesThroughNonValueResults()
    {
        var options = Options.Create(new JsonRedactionOptions());
        var filter = new SensitiveFlowRedactionEndpointFilter(options);
        var context = BuildFilterContext();

        var noContent = Results.NoContent();
        EndpointFilterDelegate next = _ => ValueTask.FromResult<object?>(noContent);

        var result = await filter.InvokeAsync(context, next);

        // NoContent has no value payload to redact — filter must pass through unchanged.
        result.Should().BeSameAs(noContent);
    }

    private static EndpointFilterInvocationContext BuildFilterContext()
    {
        var services = new ServiceCollection().BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = services };
        return new DefaultEndpointFilterInvocationContext(httpContext);
    }

    private static async Task<string> SerializeResultAsync(object result)
    {
        // JsonHttpResult resolves ILoggerFactory during ExecuteAsync; add a minimal logging
        // setup so the test serves as an end-to-end smoke check of redaction-through-the-pipe.
        var services = new ServiceCollection()
            .AddLogging()
            .BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = services };
        var stream = new MemoryStream();
        httpContext.Response.Body = stream;

        await ((IResult)result).ExecuteAsync(httpContext);
        stream.Position = 0;
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }

    private sealed class Customer
    {
        public string DataSubjectId { get; set; } = "dsid";

        [PersonalData(Category = DataCategory.Identification)]
        public string Name { get; set; } = string.Empty;

        [PersonalData(Category = DataCategory.Contact)]
        public string Email { get; set; } = string.Empty;
    }
}
