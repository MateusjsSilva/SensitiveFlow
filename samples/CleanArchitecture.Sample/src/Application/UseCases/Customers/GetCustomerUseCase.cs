using CleanArchitecture.Sample.Application.Abstractions;
using CleanArchitecture.Sample.Domain;

namespace CleanArchitecture.Sample.Application.UseCases.Customers;

public sealed class GetCustomerUseCase(ICustomerRepository repository)
{
    public Task<Customer?> ExecuteAsync(string dataSubjectId, CancellationToken cancellationToken)
        => repository.GetByDataSubjectIdAsync(dataSubjectId, cancellationToken);
}

public sealed class ListCustomersUseCase(ICustomerRepository repository)
{
    public Task<IReadOnlyList<Customer>> ExecuteAsync(int take, CancellationToken cancellationToken)
        => repository.ListAsync(take, cancellationToken);
}
