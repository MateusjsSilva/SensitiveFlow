namespace SensitiveFlow.Anonymization.Validation;

/// <summary>
/// Configuration for anonymization validation metrics.
/// </summary>
public class AnonymizationValidationOptions
{
    /// <summary>
    /// Gets or sets the k-anonymity threshold: minimum size of equivalence classes (default: 5).
    /// </summary>
    public int KAnonymityThreshold { get; set; } = 5;

    /// <summary>
    /// Gets or sets the l-diversity threshold: minimum distinct sensitive values per class (default: 2).
    /// </summary>
    public int LDiversityThreshold { get; set; } = 2;

    /// <summary>
    /// Gets or sets a value indicating whether to strictly enforce thresholds (default: true).
    /// If false, violations are logged but not fail validation.
    /// </summary>
    public bool StrictMode { get; set; } = true;

    /// <summary>
    /// Validates the options.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        if (KAnonymityThreshold <= 0)
        {
            throw new ArgumentException("KAnonymityThreshold must be greater than zero.", nameof(KAnonymityThreshold));
        }

        if (LDiversityThreshold <= 0)
        {
            throw new ArgumentException("LDiversityThreshold must be greater than zero.", nameof(LDiversityThreshold));
        }
    }
}
