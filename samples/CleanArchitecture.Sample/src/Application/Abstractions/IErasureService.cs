namespace CleanArchitecture.Sample.Application.Abstractions;

/// <summary>
/// Application-layer port for GDPR erasure. The Infrastructure layer adapts
/// SensitiveFlow's <c>IDataSubjectErasureService</c> to this interface so use
/// cases don't take a direct dependency on the library.
/// </summary>
public interface IErasureService
{
    int EraseInPlace(object entity);
}
