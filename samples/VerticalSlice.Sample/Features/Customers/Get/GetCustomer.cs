using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;
using VerticalSlice.Sample.Infrastructure.Endpoints;
using VerticalSlice.Sample.Infrastructure.Mediator;
using VerticalSlice.Sample.Infrastructure.Persistence;

namespace VerticalSlice.Sample.Features.Customers.Get;

public sealed record GetCustomerQuery(string DataSubjectId) : IRequest<GetCustomerResponse?>;

/// <summary>
/// Response DTO with redaction attributes. Even when this leaves the API as JSON,
/// SensitiveFlow.Json strips/masks the annotated fields according to the registered
/// JsonRedactionOptions and the current request context.
/// </summary>
public sealed record GetCustomerResponse(
    string DataSubjectId,
    [property: PersonalData(Category = DataCategory.Identification)]
    string Name,
    [property: PersonalData(Category = DataCategory.Contact)]
    string Email);

internal sealed class GetCustomerHandler(AppDbContext db)
    : IRequestHandler<GetCustomerQuery, GetCustomerResponse?>
{
    public async Task<GetCustomerResponse?> HandleAsync(
        GetCustomerQuery request,
        CancellationToken cancellationToken)
    {
        var customer = await db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.DataSubjectId == request.DataSubjectId, cancellationToken);

        return customer is null
            ? null
            : new GetCustomerResponse(customer.DataSubjectId, customer.Name, customer.Email);
    }
}

public sealed class GetCustomerEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        routes.MapGet("/customers/{id}", async (
            string id,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.SendAsync(new GetCustomerQuery(id), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });
    }
}
