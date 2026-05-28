using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;
using VerticalSlice.Sample.Infrastructure.Endpoints;
using VerticalSlice.Sample.Infrastructure.Mediator;
using VerticalSlice.Sample.Infrastructure.Persistence;

namespace VerticalSlice.Sample.Features.Customers.Create;

/// <summary>
/// Request body for POST /customers. The properties are annotated with
/// SensitiveFlow attributes so any response that echoes them is automatically
/// redacted by the registered <c>JsonRedaction</c> serializer.
/// </summary>
public sealed record CreateCustomerRequest(
    [property: PersonalData(Category = DataCategory.Identification)]
    string Name,
    [property: PersonalData(Category = DataCategory.Contact)]
    string Email,
    [property: SensitiveData(Category = SensitiveDataCategory.Financial)]
    string TaxId) : IRequest<CreateCustomerResponse>;

public sealed record CreateCustomerResponse(string DataSubjectId);

/// <summary>
/// Vertical-slice handler: this class owns the entire "create customer" flow,
/// from validation through persistence. No service interfaces, no DI gymnastics —
/// dependencies are injected through the primary constructor and used directly.
/// </summary>
internal sealed class CreateCustomerHandler(AppDbContext db)
    : IRequestHandler<CreateCustomerRequest, CreateCustomerResponse>
{
    public async Task<CreateCustomerResponse> HandleAsync(
        CreateCustomerRequest request,
        CancellationToken cancellationToken)
    {
        // Inline validation: trivial enough that pulling FluentValidation in would add weight without value.
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new ArgumentException("Name is required.", nameof(request));
        }
        if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@'))
        {
            throw new ArgumentException("Email is invalid.", nameof(request));
        }

        var customer = new Customer
        {
            DataSubjectId = Guid.NewGuid().ToString(),
            Name = request.Name,
            Email = request.Email,
            TaxId = request.TaxId,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        db.Customers.Add(customer);
        // The SensitiveDataAuditInterceptor (registered by AddSensitiveFlowWeb + EnableEfCoreAudit)
        // observes this SaveChanges and emits an audit record for the [PersonalData]/[SensitiveData] writes.
        await db.SaveChangesAsync(cancellationToken);

        return new CreateCustomerResponse(customer.DataSubjectId);
    }
}

/// <summary>Self-registering endpoint for this slice.</summary>
public sealed class CreateCustomerEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routes)
    {
        routes.MapPost("/customers", async (
            CreateCustomerRequest request,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.SendAsync(request, ct);
            return Results.Created($"/customers/{result.DataSubjectId}", result);
        });
    }
}
