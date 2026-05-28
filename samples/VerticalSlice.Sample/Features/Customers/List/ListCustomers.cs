using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;
using VerticalSlice.Sample.Infrastructure.Endpoints;
using VerticalSlice.Sample.Infrastructure.Mediator;
using VerticalSlice.Sample.Infrastructure.Persistence;

namespace VerticalSlice.Sample.Features.Customers.List;

public sealed record ListCustomersQuery(int Take = 20) : IRequest<IReadOnlyList<CustomerListItem>>;

public sealed record CustomerListItem(
    string DataSubjectId,
    [property: PersonalData(Category = DataCategory.Identification)]
    string Name,
    [property: PersonalData(Category = DataCategory.Contact)]
    string Email);

internal sealed class ListCustomersHandler(AppDbContext db)
    : IRequestHandler<ListCustomersQuery, IReadOnlyList<CustomerListItem>>
{
    public async Task<IReadOnlyList<CustomerListItem>> HandleAsync(
        ListCustomersQuery request,
        CancellationToken cancellationToken)
    {
        var take = Math.Clamp(request.Take, 1, 100);
        // Order by Id descending — SQLite doesn't support DateTimeOffset in ORDER BY, and Id
        // grows monotonically with inserts so the effect is the same for this sample.
        var customers = await db.Customers
            .AsNoTracking()
            .OrderByDescending(c => c.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        return customers
            .Select(c => new CustomerListItem(c.DataSubjectId, c.Name, c.Email))
            .ToList();
    }
}

public sealed class ListCustomersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        routes.MapGet("/customers", async (
            IMediator mediator,
            CancellationToken ct,
            int take = 20) =>
        {
            var result = await mediator.SendAsync(new ListCustomersQuery(take), ct);
            return Results.Ok(result);
        });
    }
}
