namespace SensitiveFlow.Anonymization.Validation;

/// <summary>
/// Result of anonymization validation check.
/// </summary>
public class AnonymizationValidationResult
{
    /// <summary>
    /// Gets or sets whether the anonymization meets the validation threshold.
    /// </summary>
    public bool IsValid { get; set; }

    /// <summary>
    /// Gets or sets the validation metric type (k-anonymity, l-diversity).
    /// </summary>
    public string? MetricType { get; set; }

    /// <summary>
    /// Gets or sets the actual metric score achieved (k value, l value, etc).
    /// </summary>
    public int Score { get; set; }

    /// <summary>
    /// Gets or sets a human-readable message describing the validation result.
    /// </summary>
    public string? Message { get; set; }
}
