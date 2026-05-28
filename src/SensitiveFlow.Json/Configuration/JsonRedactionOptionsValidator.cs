using Microsoft.Extensions.Options;

namespace SensitiveFlow.Json.Configuration;

/// <summary>
/// Validates <see cref="JsonRedactionOptions"/> at startup so misconfiguration surfaces
/// at process start instead of as silently broken JSON output later.
/// </summary>
public sealed class JsonRedactionOptionsValidator : IValidateOptions<JsonRedactionOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, JsonRedactionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.RedactedPlaceholder))
        {
            return ValidateOptionsResult.Fail(
                "JsonRedactionOptions.RedactedPlaceholder must not be null, empty, or whitespace. " +
                "An empty placeholder makes redacted JSON values indistinguishable from absent ones.");
        }

        return ValidateOptionsResult.Success;
    }
}
