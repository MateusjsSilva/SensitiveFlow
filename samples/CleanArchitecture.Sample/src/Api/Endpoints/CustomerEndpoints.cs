using CleanArchitecture.Sample.Application.UseCases.Customers;
using CleanArchitecture.Sample.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;

namespace CleanArchitecture.Sample.Api.Endpoints;

/// <summary>
/// Minimal API endpoints mapped onto the use cases. The Api translates HTTP into
/// use-case calls — no business logic, no SensitiveFlow APIs, only DTOs.
/// </summary>
public static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/customers");

        group.MapPost("/", async (
            CreateCustomerRequest body,
            CreateCustomerUseCase useCase,
            CancellationToken ct) =>
        {
            var output = await useCase.ExecuteAsync(
                new CreateCustomerInput(body.Name, body.Email, body.TaxId), ct);
            return Results.Created($"/customers/{output.DataSubjectId}",
                new CreateCustomerResponse(output.DataSubjectId));
        });

        group.MapGet("/", async (
            ListCustomersUseCase useCase,
            CancellationToken ct,
            int take = 20) =>
        {
            var customers = await useCase.ExecuteAsync(take, ct);
            return Results.Ok(customers.Select(ToResponse));
        });

        group.MapGet("/{id}", async (
            string id,
            GetCustomerUseCase useCase,
            CancellationToken ct) =>
        {
            var customer = await useCase.ExecuteAsync(id, ct);
            return customer is null ? Results.NotFound() : Results.Ok(ToResponse(customer));
        });

        group.MapDelete("/{id}", async (
            string id,
            EraseCustomerUseCase useCase,
            CancellationToken ct) =>
        {
            var output = await useCase.ExecuteAsync(id, ct);
            return output.Erased ? Results.Ok(output) : Results.NotFound();
        });

        return routes;
    }

    private static CustomerResponse ToResponse(Customer c)
        => new(c.DataSubjectId, c.Name, c.Email);
}

public sealed record CreateCustomerRequest(string Name, string Email, string TaxId);

public sealed record CreateCustomerResponse(string DataSubjectId);

/// <summary>
/// Response DTO. Re-annotated here because the JSON redactor reads attributes from
/// the serialized type — declarative redaction works whether the type is a domain
/// entity or a presentation DTO.
/// </summary>
public sealed record CustomerResponse(
    string DataSubjectId,
    [property: PersonalData(Category = DataCategory.Identification)] string Name,
    [property: PersonalData(Category = DataCategory.Contact)] string Email);
