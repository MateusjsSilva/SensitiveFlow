using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;

namespace ECommerce.Production.Sample.Models;

/// <summary>
/// Customer entity with personal/sensitive data annotations for GDPR compliance.
/// </summary>
public class Customer
{
    /// <summary>Gets or sets the customer identifier. The customer is its own data subject,
    /// so this id is what the audit trail correlates rows by.</summary>
    [DataSubjectId]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Gets or sets the customer's full name.</summary>
    [PersonalData(Category = DataCategory.Identification)]
    [Mask(MaskKind.Name)]
    [Redaction(Audit = OutputRedactionAction.Mask)]
    public string FullName { get; set; } = string.Empty;

    /// <summary>Gets or sets the customer's email address.</summary>
    [PersonalData(Category = DataCategory.Contact)]
    [Mask(MaskKind.Email)]
    [Redaction(Audit = OutputRedactionAction.Mask)]
    public string Email { get; set; } = string.Empty;

    /// <summary>Gets or sets the customer's phone number.</summary>
    [PersonalData(Category = DataCategory.Contact)]
    [Mask(MaskKind.Phone)]
    [Redaction(Audit = OutputRedactionAction.Mask)]
    public string? Phone { get; set; }

    /// <summary>Gets or sets the customer's address.</summary>
    [PersonalData(Category = DataCategory.Contact)]
    [Redaction(ApiResponse = OutputRedactionAction.Omit, Audit = OutputRedactionAction.Redact)]
    public string? Address { get; set; }

    /// <summary>Gets or sets the customer's credit card (sensitive financial data).</summary>
    [SensitiveData(Category = SensitiveDataCategory.Financial)]
    [Redaction(ApiResponse = OutputRedactionAction.Mask, Audit = OutputRedactionAction.Pseudonymize)]
    public string? CreditCard { get; set; }

    /// <summary>Gets or sets customer preferences and profile data.</summary>
    public CustomerProfile? Profile { get; set; }

    /// <summary>Gets or sets the customer's orders.</summary>
    public ICollection<Order> Orders { get; set; } = new List<Order>();

    /// <summary>Gets or sets creation timestamp.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Gets or sets logical deletion timestamp for GDPR erasure tracking.</summary>
    public DateTime? DeletedAt { get; set; }

    /// <summary>Gets or sets a value indicating whether customer data is anonymized.</summary>
    public bool IsAnonymized { get; set; }
}

/// <summary>
/// Customer profile with additional personal preferences.
/// </summary>
public class CustomerProfile
{
    /// <summary>Gets or sets the customer's birth date.</summary>
    [PersonalData(Category = DataCategory.Identification)]
    [Redaction(ApiResponse = OutputRedactionAction.Redact, Audit = OutputRedactionAction.Redact)]
    public DateTime? DateOfBirth { get; set; }

    /// <summary>Gets or sets preferred language.</summary>
    public string PreferredLanguage { get; set; } = "en-US";

    /// <summary>Gets or sets marketing opt-in preference.</summary>
    public bool OptInMarketing { get; set; } = false;

    /// <summary>Gets or sets the last login timestamp.</summary>
    public DateTime? LastLogin { get; set; }
}
