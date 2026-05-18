namespace SensitiveFlow.Core.Interfaces;

/// <summary>
/// Marker interface for <see cref="IPseudonymizer"/> implementations that cannot reverse a token
/// back to its original value (e.g. one-way HMAC hashes).
/// </summary>
/// <remarks>
/// <para>
/// Implementations marked with this interface advertise that <see cref="IPseudonymizer.Reverse(string)"/>
/// will always throw <see cref="System.NotSupportedException"/>. Startup diagnostics use this signal
/// to suppress warnings about missing <see cref="ITokenStore"/> registrations — a token store is only
/// meaningful for reversible pseudonymization.
/// </para>
/// <para>
/// Note: pseudonymized values produced by these implementations are still considered personal data
/// under GDPR/LGPD — the lack of reversibility does not make them anonymous.
/// </para>
/// </remarks>
public interface INonReversiblePseudonymizer : IPseudonymizer
{
}
