using CleanArchitecture.Sample.Application.Abstractions;
using CleanArchitecture.Sample.Domain;

namespace CleanArchitecture.Sample.Application.UseCases.Customers;

public sealed record CreateCustomerInput(string Name, string Email, string TaxId);
public sealed record CreateCustomerOutput(string DataSubjectId);

public sealed class CreateCustomerUseCase(ICustomerRepository repository)
{
    public async Task<CreateCustomerOutput> ExecuteAsync(CreateCustomerInput input, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            throw new ArgumentException("Name is required.", nameof(input));
        }
        if (string.IsNullOrWhiteSpace(input.Email) || !input.Email.Contains('@'))
        {
            throw new ArgumentException("Email is invalid.", nameof(input));
        }

        var customer = new Customer
        {
            DataSubjectId = Guid.NewGuid().ToString(),
            Name = input.Name,
            Email = input.Email,
            TaxId = input.TaxId,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await repository.AddAsync(customer, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return new CreateCustomerOutput(customer.DataSubjectId);
    }
}
