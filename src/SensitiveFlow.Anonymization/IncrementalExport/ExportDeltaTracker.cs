namespace SensitiveFlow.Anonymization.IncrementalExport;

/// <summary>
/// Tracks which entities have changed since the last export snapshot, enabling incremental exports.
/// </summary>
public class ExportDeltaTracker
{
    private readonly Dictionary<string, (DateTime timestamp, int version)> _lastSnapshots;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExportDeltaTracker"/> class.
    /// </summary>
    public ExportDeltaTracker()
    {
        _lastSnapshots = new Dictionary<string, (DateTime, int)>(StringComparer.Ordinal);
    }

    /// <summary>
    /// Records the snapshot timestamp and version for an entity type.
    /// </summary>
    /// <param name="entityType">Fully qualified entity type name.</param>
    /// <param name="timestamp">Snapshot timestamp.</param>
    /// <param name="version">Snapshot version number.</param>
    public void RecordSnapshot(string entityType, DateTime timestamp, int version)
    {
        if (entityType == null)
        {
            throw new ArgumentNullException(nameof(entityType));
        }

        _lastSnapshots[entityType] = (timestamp, version);
    }

    /// <summary>
    /// Gets the last snapshot information for an entity type, or null if never exported.
    /// </summary>
    /// <param name="entityType">Fully qualified entity type name.</param>
    /// <returns>Tuple of (timestamp, version), or null if no prior snapshot.</returns>
    public (DateTime timestamp, int version)? GetLastSnapshot(string entityType)
    {
        if (entityType == null)
        {
            throw new ArgumentNullException(nameof(entityType));
        }

        return _lastSnapshots.TryGetValue(entityType, out var snapshot) ? snapshot : null;
    }

    /// <summary>
    /// Determines whether the given entity type needs a fresh export since the last snapshot.
    /// </summary>
    /// <param name="entityType">Fully qualified entity type name.</param>
    /// <param name="lastModifiedUtc">Last modification timestamp of the entity records.</param>
    /// <returns>True if entity has never been exported or was modified since last export.</returns>
    public bool NeedsExport(string entityType, DateTime lastModifiedUtc)
    {
        if (entityType == null)
        {
            throw new ArgumentNullException(nameof(entityType));
        }

        var snapshot = GetLastSnapshot(entityType);
        if (snapshot == null)
        {
            return true;
        }

        return lastModifiedUtc > snapshot.Value.timestamp;
    }

    /// <summary>
    /// Clears all recorded snapshots.
    /// </summary>
    public void Clear()
    {
        _lastSnapshots.Clear();
    }
}
