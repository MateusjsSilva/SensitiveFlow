using CleanArchitecture.Sample.Domain;

namespace CleanArchitecture.Sample.Application.Abstractions;

/// <summary>
/// Application-layer port. The Infrastructure layer provides the EF Core adapter;
/// keeping this interface here lets use cases stay free of persistence concerns.
/// </summary>
public interface ICustomerRepository
{
    Task<Customer?> GetByDataSubjectIdAsync(string dataSubjectId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Customer>> ListAsync(int take, CancellationToken cancellationToken);
    Task AddAsync(Customer customer, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
