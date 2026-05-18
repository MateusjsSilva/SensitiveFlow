namespace SensitiveFlow.Anonymization.Validation;

/// <summary>
/// Validates that anonymized data truly removes identifiers using k-anonymity and l-diversity metrics.
/// </summary>
public class AnonymizationValidator
{
    private readonly AnonymizationValidationOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="AnonymizationValidator"/> class.
    /// </summary>
    /// <param name="options">Validation options.</param>
    public AnonymizationValidator(AnonymizationValidationOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        options.Validate();
        _options = options;
    }

    /// <summary>
    /// Validates if a dataset meets k-anonymity threshold (each quasi-identifier combination appears k+ times).
    /// </summary>
    /// <param name="records">Records to validate.</param>
    /// <param name="quasiIdentifierColumns">Column names considered quasi-identifiers (name, email, etc).</param>
    /// <returns>Validation result with k-anonymity score.</returns>
    public AnonymizationValidationResult ValidateKAnonymity(
        IEnumerable<IReadOnlyDictionary<string, object?>> records,
        IEnumerable<string> quasiIdentifierColumns)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(quasiIdentifierColumns);

        var columnList = quasiIdentifierColumns.ToList();
        if (columnList.Count == 0)
        {
            return new AnonymizationValidationResult
            {
                IsValid = true,
                MetricType = "k-anonymity",
                Message = "No quasi-identifiers specified; trivially k-anonymous."
            };
        }

        var equivalenceClasses = new Dictionary<string, int>(StringComparer.Ordinal);
        var minK = int.MaxValue;

        foreach (var record in records)
        {
            var signature = BuildSignature(record, columnList);
            if (signature == null)
            {
                continue;
            }

            if (equivalenceClasses.TryGetValue(signature, out var count))
            {
                equivalenceClasses[signature] = count + 1;
            }
            else
            {
                equivalenceClasses[signature] = 1;
            }
        }

        if (equivalenceClasses.Count == 0)
        {
            return new AnonymizationValidationResult
            {
                IsValid = true,
                MetricType = "k-anonymity",
                Score = 0,
                Message = "No records to validate."
            };
        }

        foreach (var count in equivalenceClasses.Values)
        {
            if (count < minK)
            {
                minK = count;
            }
        }

        var isValid = minK >= _options.KAnonymityThreshold;
        return new AnonymizationValidationResult
        {
            IsValid = isValid,
            MetricType = "k-anonymity",
            Score = minK,
            Message = isValid
                ? $"k-anonymity satisfied: minimum equivalence class size = {minK}"
                : $"k-anonymity violated: minimum equivalence class size = {minK}, threshold = {_options.KAnonymityThreshold}"
        };
    }

    /// <summary>
    /// Validates if a dataset meets l-diversity threshold (each equivalence class has l+ distinct sensitive values).
    /// </summary>
    /// <param name="records">Records to validate.</param>
    /// <param name="quasiIdentifierColumns">Column names for equivalence classes.</param>
    /// <param name="sensitiveColumn">Column name containing sensitive attribute.</param>
    /// <returns>Validation result with l-diversity score.</returns>
    public AnonymizationValidationResult ValidateLDiversity(
        IEnumerable<IReadOnlyDictionary<string, object?>> records,
        IEnumerable<string> quasiIdentifierColumns,
        string sensitiveColumn)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(quasiIdentifierColumns);
        ArgumentNullException.ThrowIfNull(sensitiveColumn);

        var columnList = quasiIdentifierColumns.ToList();
        var classValues = new Dictionary<string, HashSet<object?>>(StringComparer.Ordinal);
        var minL = int.MaxValue;

        foreach (var record in records)
        {
            var signature = BuildSignature(record, columnList);
            if (signature == null)
            {
                continue;
            }

            if (record.TryGetValue(sensitiveColumn, out var sensitiveValue))
            {
                if (!classValues.ContainsKey(signature))
                {
                    classValues[signature] = new HashSet<object?>();
                }

                classValues[signature].Add(sensitiveValue);
            }
        }

        if (classValues.Count == 0)
        {
            return new AnonymizationValidationResult
            {
                IsValid = true,
                MetricType = "l-diversity",
                Score = 0,
                Message = "No records to validate."
            };
        }

        foreach (var distinctValues in classValues.Values)
        {
            if (distinctValues.Count < minL)
            {
                minL = distinctValues.Count;
            }
        }

        var isValid = minL >= _options.LDiversityThreshold;
        return new AnonymizationValidationResult
        {
            IsValid = isValid,
            MetricType = "l-diversity",
            Score = minL,
            Message = isValid
                ? $"l-diversity satisfied: minimum distinct values = {minL}"
                : $"l-diversity violated: minimum distinct values = {minL}, threshold = {_options.LDiversityThreshold}"
        };
    }

    private static string? BuildSignature(IReadOnlyDictionary<string, object?> record, IEnumerable<string> columns)
    {
        var parts = new List<string>();
        foreach (var col in columns)
        {
            if (record.TryGetValue(col, out var value))
            {
                parts.Add(value?.ToString() ?? "[NULL]");
            }
            else
            {
                parts.Add("[MISSING]");
            }
        }

        return parts.Count == 0 ? null : string.Join("|", parts);
    }
}
