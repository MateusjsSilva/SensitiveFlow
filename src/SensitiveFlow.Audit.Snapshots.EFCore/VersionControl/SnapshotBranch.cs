namespace SensitiveFlow.Audit.Snapshots.EFCore.VersionControl;

/// <summary>
/// Represents a branch in the snapshot version history.
/// </summary>
public class SnapshotBranch
{
    /// <summary>
    /// Name of the branch.
    /// </summary>
    public string BranchName { get; set; } = null!;

    /// <summary>
    /// ID of the current HEAD version on this branch.
    /// </summary>
    public string HeadVersionId { get; set; } = null!;

    /// <summary>
    /// ID of the parent branch (for tracking ancestry).
    /// </summary>
    public string? ParentBranchName { get; set; }

    /// <summary>
    /// Timestamp when branch was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this branch was merged into parent (null if not merged).
    /// </summary>
    public DateTime? MergedAt { get; set; }

    /// <summary>
    /// Description of what this branch represents.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Number of commits on this branch.
    /// </summary>
    public int CommitCount { get; set; }

    /// <summary>
    /// Indicates whether this is the main/trunk branch.
    /// </summary>
    public bool IsMainBranch => BranchName == "main" || BranchName == "master" || BranchName == "trunk";

    /// <summary>
    /// Indicates whether this branch has been merged.
    /// </summary>
    public bool IsMerged => MergedAt.HasValue;

    /// <summary>
    /// Validates branch configuration.
    /// </summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(BranchName))
        {
            throw new InvalidOperationException("BranchName cannot be null or empty.");
        }
        if (string.IsNullOrWhiteSpace(HeadVersionId))
        {
            throw new InvalidOperationException("HeadVersionId cannot be null or empty.");
        }
        if (CommitCount < 0)
        {
            throw new InvalidOperationException("CommitCount cannot be negative.");
        }
    }
}
