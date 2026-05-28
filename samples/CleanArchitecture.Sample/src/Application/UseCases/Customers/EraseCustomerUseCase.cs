using CleanArchitecture.Sample.Application.Abstractions;

namespace CleanArchitecture.Sample.Application.UseCases.Customers;

public sealed record EraseCustomerOutput(bool Erased, int PropertiesOverwritten);

public sealed class EraseCustomerUseCase(
    ICustomerRepository repository,
    IErasureService erasureService)
{
    public async Task<EraseCustomerOutput> ExecuteAsync(string dataSubjectId, CancellationToken cancellationToken)
    {
        var customer = await repository.GetByDataSubjectIdAsync(dataSubjectId, cancellationToken);
        if (customer is null)
        {
            return new EraseCustomerOutput(Erased: false, PropertiesOverwritten: 0);
        }

        var overwritten = erasureService.EraseInPlace(customer);
        await repository.SaveChangesAsync(cancellationToken);
        return new EraseCustomerOutput(Erased: true, PropertiesOverwritten: overwritten);
    }
}
