namespace SensitiveFlow.Audit.EFCore.Snapshots;

/// <summary>
/// Represents an immutable, append-only snapshot of audit state at a specific point in time.
/// </summary>
public class ImmutableSnapshot
{
    /// <summary>
    /// Gets or sets the unique snapshot identifier.
    /// </summary>
    public string SnapshotId { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// Gets or sets the data subject ID associated with this snapshot.
    /// </summary>
    public required string DataSubjectId { get; set; }

    /// <summary>
    /// Gets or sets the timestamp when the snapshot was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets a hash of the snapshot content for integrity verification.
    /// </summary>
    public string? ContentHash { get; set; }

    /// <summary>
    /// Gets or sets the audit record count at the time of snapshot.
    /// </summary>
    public int RecordCount { get; set; }

    /// <summary>
    /// Gets or sets the serialized snapshot data (JSON).
    /// </summary>
    public required string SnapshotData { get; set; }

    /// <summary>
    /// Gets or sets whether this snapshot has been verified for integrity.
    /// </summary>
    public bool IsVerified { get; set; }

    /// <summary>
    /// Gets or sets the verification timestamp if verified.
    /// </summary>
    public DateTime? VerifiedAt { get; set; }

    /// <summary>
    /// Computes the content hash for integrity verification.
    /// </summary>
    /// <returns>SHA256 hash of the snapshot data.</returns>
    public string ComputeContentHash()
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(SnapshotData));
        return Convert.ToHexString(hash);
    }

    /// <summary>
    /// Verifies the snapshot's content integrity against the stored hash.
    /// </summary>
    /// <returns>True if the hash matches; false otherwise.</returns>
    public bool VerifyIntegrity()
    {
        if (string.IsNullOrEmpty(ContentHash))
        {
            return false;
        }

        var computed = ComputeContentHash();
        var isValid = string.Equals(computed, ContentHash, StringComparison.OrdinalIgnoreCase);

        if (isValid)
        {
            IsVerified = true;
            VerifiedAt = DateTime.UtcNow;
        }

        return isValid;
    }
}
