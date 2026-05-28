using CleanArchitecture.Sample.Application.Abstractions;
using SensitiveFlow.Anonymization.Erasure;

namespace CleanArchitecture.Sample.Infrastructure.Anonymization;

/// <summary>
/// Adapts SensitiveFlow's <see cref="IDataSubjectErasureService"/> to the
/// application-layer port <see cref="IErasureService"/>. Lets the Application
/// layer call erasure without compiling against the library.
/// </summary>
internal sealed class ErasureServiceAdapter(IDataSubjectErasureService inner) : IErasureService
{
    public int EraseInPlace(object entity) => inner.Erase(entity);
}
