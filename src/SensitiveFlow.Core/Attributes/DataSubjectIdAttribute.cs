namespace SensitiveFlow.Core.Attributes;

/// <summary>
/// Marks a property as the data subject identifier used by the audit interceptor to
/// correlate records to an individual (GDPR/LGPD "data subject"). Use this when the
/// property is not literally named <c>DataSubjectId</c> or <c>UserId</c> — for example,
/// when the entity itself is the data subject and its primary key is the subject id,
/// or when the subject lives on a foreign key (e.g. <c>CustomerId</c> on an Order).
/// </summary>
/// <remarks>
/// <para>
/// Resolution order in the audit interceptor:
/// <list type="number">
/// <item><description><see cref="CompositeDataSubjectIdAttribute"/> on the class</description></item>
/// <item><description>A property carrying <see cref="DataSubjectIdAttribute"/></description></item>
/// <item><description>A property literally named <c>DataSubjectId</c> or <c>UserId</c></description></item>
/// </list>
/// The property type must be <c>string</c>, <c>Guid</c>, or <c>Guid?</c> and must have a
/// stable, non-empty value before <c>SaveChanges</c> — database-generated values (such
/// as auto-increment <c>int</c> keys) are not safe because they are zero/null at the
/// moment the audit record is captured.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// public class Customer
/// {
///     [DataSubjectId]
///     public string Id { get; set; } = Guid.NewGuid().ToString();
///
///     [PersonalData]
///     public string Email { get; set; } = string.Empty;
/// }
///
/// public class Order
/// {
///     public string Id { get; set; } = Guid.NewGuid().ToString();
///
///     // Audit rows for the order correlate to the customer who placed it.
///     [DataSubjectId]
///     public string CustomerId { get; set; } = string.Empty;
///
///     [SensitiveData]
///     public string? PaymentMethod { get; set; }
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class DataSubjectIdAttribute : Attribute
{
}
