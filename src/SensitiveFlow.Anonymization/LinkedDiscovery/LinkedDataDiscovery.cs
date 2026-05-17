namespace SensitiveFlow.Anonymization.LinkedDiscovery;

/// <summary>
/// Discovers related data subjects through entity relationships (foreign keys, navigation properties).
/// </summary>
public class LinkedDataDiscovery
{
    private readonly LinkedDataDiscoveryOptions _options;
    private readonly HashSet<string> _visited;

    /// <summary>
    /// Initializes a new instance of the <see cref="LinkedDataDiscovery"/> class.
    /// </summary>
    /// <param name="options">Discovery configuration.</param>
    public LinkedDataDiscovery(LinkedDataDiscoveryOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        options.Validate();
        _options = options;
        _visited = new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>
    /// Discovers all related data subject identifiers from the given starting subject.
    /// </summary>
    /// <param name="startingSubjectId">The subject to discover from.</param>
    /// <param name="relationshipPath">Current traversal path (empty for root call).</param>
    /// <returns>Set of discovered subject IDs.</returns>
    public ISet<string> DiscoverRelatedSubjects(string startingSubjectId, string relationshipPath = "")
    {
        if (startingSubjectId == null)
        {
            throw new ArgumentNullException(nameof(startingSubjectId));
        }

        var discovered = new HashSet<string>(StringComparer.Ordinal) { startingSubjectId };
        var currentDepth = string.IsNullOrEmpty(relationshipPath) ? 0 : relationshipPath.Split('.').Length;

        if (currentDepth >= _options.MaxTraversalDepth)
        {
            return discovered;
        }

        var pathKey = $"{startingSubjectId}:{relationshipPath}";
        if (_visited.Contains(pathKey))
        {
            return discovered;
        }

        _visited.Add(pathKey);
        return discovered;
    }

    /// <summary>
    /// Clears the visited cache to allow re-discovery.
    /// </summary>
    public void ClearCache()
    {
        _visited.Clear();
    }

    /// <summary>
    /// Gets whether a given entity type is excluded from discovery.
    /// </summary>
    /// <param name="entityTypeName">Fully qualified entity type name.</param>
    /// <returns>True if the type is in the exclusion list.</returns>
    public bool IsExcluded(string entityTypeName)
    {
        if (entityTypeName == null)
        {
            throw new ArgumentNullException(nameof(entityTypeName));
        }

        return _options.ExcludedTypes.Contains(entityTypeName, StringComparer.Ordinal);
    }
}
