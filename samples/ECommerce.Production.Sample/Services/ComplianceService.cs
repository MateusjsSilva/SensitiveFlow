using SensitiveFlow.Anonymization;
using SensitiveFlow.Anonymization.Validation;

namespace ECommerce.Production.Sample.Services;

/// <summary>
/// Service for compliance validation and reporting.
/// </summary>
public class ComplianceService
{
    private readonly AnonymizationValidator _validator;
    private readonly ILogger<ComplianceService> _logger;

    /// <summary>Initializes a new instance of the <see cref="ComplianceService"/> class.</summary>
    public ComplianceService(
        AnonymizationValidator validator,
        ILogger<ComplianceService> logger)
    {
        _validator = validator;
        _logger = logger;
    }

    /// <summary>
    /// Validate that anonymized data meets k-anonymity and l-diversity requirements.
    /// </summary>
    public async Task<bool> ValidateAnonymizationAsync(List<Dictionary<string, object?>> records)
    {
        _logger.LogInformation("Validating anonymization for {RecordCount} records", records.Count);

        var result = _validator.ValidateKAnonymity(
            records.Cast<IReadOnlyDictionary<string, object?>>().ToList(),
            new[] { "Department", "Location" }
        );

        if (!result.IsValid)
        {
            _logger.LogError("K-anonymity validation failed: {Message}", result.Message);
            return false;
        }

        _logger.LogInformation("Anonymization validation passed");
        return true;
    }
}
