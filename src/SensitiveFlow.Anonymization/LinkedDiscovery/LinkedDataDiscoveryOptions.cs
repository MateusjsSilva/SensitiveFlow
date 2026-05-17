namespace SensitiveFlow.Anonymization.LinkedDiscovery;

/// <summary>
/// Configuration for discovering related data subjects through foreign key relationships.
/// </summary>
public class LinkedDataDiscoveryOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether linked discovery is enabled (default: true).
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum depth to traverse relationships (default: 3).
    /// </summary>
    public int MaxTraversalDepth { get; set; } = 3;

    /// <summary>
    /// Gets or sets entity types to exclude from discovery (e.g., audit-only tables).
    /// </summary>
    public List<string> ExcludedTypes { get; set; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether to follow reverse navigation properties (default: true).
    /// </summary>
    public bool IncludeReverseNavigations { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum number of related records to fetch per link (default: 10000).
    /// </summary>
    public int MaxRecordsPerLink { get; set; } = 10000;

    /// <summary>
    /// Validates the options.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        if (MaxTraversalDepth <= 0)
        {
            throw new ArgumentException("MaxTraversalDepth must be greater than zero.", nameof(MaxTraversalDepth));
        }

        if (MaxRecordsPerLink <= 0)
        {
            throw new ArgumentException("MaxRecordsPerLink must be greater than zero.", nameof(MaxRecordsPerLink));
        }
    }
}
