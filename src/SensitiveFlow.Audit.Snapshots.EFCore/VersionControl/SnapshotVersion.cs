namespace SensitiveFlow.Audit.Snapshots.EFCore.VersionControl;

/// <summary>
/// Represents a single version in the snapshot history.
/// </summary>
public class SnapshotVersion
{
    /// <summary>
    /// Unique identifier for this version.
    /// </summary>
    public string VersionId { get; set; } = null!;

    /// <summary>
    /// Parent version ID (null for root/first version).
    /// </summary>
    public string? ParentVersionId { get; set; }

    /// <summary>
    /// Branch name this version belongs to.
    /// </summary>
    public string BranchName { get; set; } = "main";

    /// <summary>
    /// Version number (for ordering within a branch).
    /// </summary>
    public int SequenceNumber { get; set; }

    /// <summary>
    /// Snapshot content at this version.
    /// </summary>
    public string SnapshotContent { get; set; } = null!;

    /// <summary>
    /// Entity ID this version tracks.
    /// </summary>
    public string EntityId { get; set; } = null!;

    /// <summary>
    /// Entity type name.
    /// </summary>
    public string EntityType { get; set; } = null!;

    /// <summary>
    /// Author/actor who made this change.
    /// </summary>
    public string? Author { get; set; }

    /// <summary>
    /// Description/comment for this version.
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// Timestamp when version was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// List of child version IDs (for branching).
    /// </summary>
    public List<string> ChildVersionIds { get; set; } = new();

    /// <summary>
    /// Indicates whether this is a merge commit.
    /// </summary>
    public bool IsMergeCommit { get; set; }

    /// <summary>
    /// Parent IDs if this is a merge (two or more).
    /// </summary>
    public List<string> MergeParentIds { get; set; } = new();

    /// <summary>
    /// Gets whether this is the root version (no parent).
    /// </summary>
    public bool IsRoot => string.IsNullOrEmpty(ParentVersionId);

    /// <summary>
    /// Gets whether this version has multiple children (branching point).
    /// </summary>
    public bool IsBranchingPoint => ChildVersionIds.Count > 1;
}
