using Microsoft.Extensions.Options;

namespace SensitiveFlow.Logging.Configuration;

/// <summary>
/// Validates <see cref="SensitiveLoggingOptions"/> at startup. Rejects values that would
/// make redaction silently broken at runtime — an empty placeholder would mean redacted
/// log fields appear blank instead of obviously masked, defeating the purpose.
/// </summary>
/// <remarks>
/// Registered alongside <see cref="SensitiveLoggingOptions"/> by
/// <c>AddSensitiveFlowLogging</c>. Triggers via the <see cref="IOptions{TOptions}"/>
/// resolution path or by <c>OptionsBuilder.ValidateOnStart()</c> if the host opts in.
/// </remarks>
public sealed class SensitiveLoggingOptionsValidator : IValidateOptions<SensitiveLoggingOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, SensitiveLoggingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.RedactedPlaceholder))
        {
            return ValidateOptionsResult.Fail(
                "SensitiveLoggingOptions.RedactedPlaceholder must not be null, empty, or whitespace. " +
                "An empty placeholder makes redacted log values appear blank instead of clearly masked, " +
                "which defeats the purpose of redaction.");
        }

        return ValidateOptionsResult.Success;
    }
}
