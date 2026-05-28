using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using SensitiveFlow.Anonymization.Erasure;
using VerticalSlice.Sample.Infrastructure.Endpoints;
using VerticalSlice.Sample.Infrastructure.Mediator;
using VerticalSlice.Sample.Infrastructure.Persistence;

namespace VerticalSlice.Sample.Features.Customers.Erase;

/// <summary>
/// "Right to be forgotten" command. Triggers SensitiveFlow's
/// <see cref="IDataSubjectErasureService"/> which overwrites every annotated
/// property on the entity with the configured erasure marker.
/// </summary>
public sealed record EraseCustomerCommand(string DataSubjectId) : IRequest<EraseCustomerResponse>;

public sealed record EraseCustomerResponse(bool Erased, int PropertiesOverwritten);

internal sealed class EraseCustomerHandler(
    AppDbContext db,
    IDataSubjectErasureService erasureService)
    : IRequestHandler<EraseCustomerCommand, EraseCustomerResponse>
{
    public async Task<EraseCustomerResponse> HandleAsync(
        EraseCustomerCommand request,
        CancellationToken cancellationToken)
    {
        var customer = await db.Customers
            .FirstOrDefaultAsync(c => c.DataSubjectId == request.DataSubjectId, cancellationToken);

        if (customer is null)
        {
            return new EraseCustomerResponse(Erased: false, PropertiesOverwritten: 0);
        }

        var overwritten = erasureService.Erase(customer);
        // The interceptor records this SaveChanges as a sensitive-data update (Anonymize semantics),
        // so the audit trail captures the GDPR erasure event without any extra plumbing.
        await db.SaveChangesAsync(cancellationToken);

        return new EraseCustomerResponse(Erased: true, PropertiesOverwritten: overwritten);
    }
}

public sealed class EraseCustomerEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        routes.MapDelete("/customers/{id}", async (
            string id,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.SendAsync(new EraseCustomerCommand(id), ct);
            return result.Erased ? Results.Ok(result) : Results.NotFound();
        });
    }
}
