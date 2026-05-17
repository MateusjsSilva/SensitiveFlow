using SensitiveFlow.Core;

namespace ECommerce.Production.Sample.Models;

/// <summary>
/// Customer entity with personal and sensitive data annotations for GDPR compliance.
/// </summary>
[DataSubjectId(nameof(Id))]
public class Customer
{
    /// <summary>Gets or sets the customer identifier.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Gets or sets the customer's full name (personal data).</summary>
    [PersonalData(DataCategory.Contact)]
    [Redaction(OutputRedactionAction.Mask)]
    public string FullName { get; set; } = string.Empty;

    /// <summary>Gets or sets the customer's email address (personal data).</summary>
    [PersonalData(DataCategory.Contact)]
    [Redaction(OutputRedactionAction.Mask, MaskingMethod.Email)]
    public string Email { get; set; } = string.Empty;

    /// <summary>Gets or sets the customer's phone number (personal data).</summary>
    [PersonalData(DataCategory.Contact)]
    [Redaction(OutputRedactionAction.Mask, MaskingMethod.Phone)]
    public string? Phone { get; set; }

    /// <summary>Gets or sets the customer's address (personal data).</summary>
    [PersonalData(DataCategory.Address)]
    [Redaction(OutputRedactionAction.Omit)]
    public string? Address { get; set; }

    /// <summary>Gets or sets the customer's credit card (sensitive data).</summary>
    [SensitiveData(SensitiveDataCategory.Credential)]
    [Redaction(OutputRedactionAction.Mask, MaskingMethod.CreditCard)]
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
[Owned]
public class CustomerProfile
{
    /// <summary>Gets or sets the customer's birth date (personal data).</summary>
    [PersonalData(DataCategory.Identification)]
    [Redaction(OutputRedactionAction.Mask)]
    public DateTime? DateOfBirth { get; set; }

    /// <summary>Gets or sets preferred language.</summary>
    public string PreferredLanguage { get; set; } = "en-US";

    /// <summary>Gets or sets marketing opt-in preference.</summary>
    public bool OptInMarketing { get; set; } = false;

    /// <summary>Gets or sets the last login timestamp.</summary>
    public DateTime? LastLogin { get; set; }
}
