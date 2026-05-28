using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;

namespace CleanArchitecture.Sample.Domain;

/// <summary>
/// Domain aggregate. The PII attributes live on the domain entity (not on a DTO),
/// so they travel with the data through every layer. The library reads them by
/// reflection — Domain stays unaware of the DI/EF/HTTP infrastructure that
/// powers redaction.
/// </summary>
public sealed class Customer
{
    public int Id { get; set; }
    public string DataSubjectId { get; set; } = string.Empty;

    [PersonalData(Category = DataCategory.Identification)]
    public string Name { get; set; } = string.Empty;

    [PersonalData(Category = DataCategory.Contact)]
    public string Email { get; set; } = string.Empty;

    [SensitiveData(Category = SensitiveDataCategory.Financial)]
    public string TaxId { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
