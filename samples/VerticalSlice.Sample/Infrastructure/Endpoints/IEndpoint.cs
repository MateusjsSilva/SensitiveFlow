using Microsoft.AspNetCore.Routing;

namespace VerticalSlice.Sample.Infrastructure.Endpoints;

/// <summary>
/// Each feature implements this interface to register its own route. Program.cs
/// discovers and maps all endpoints at startup, so adding a new vertical slice
/// is a single-file change.
/// </summary>
public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder routes);
}
