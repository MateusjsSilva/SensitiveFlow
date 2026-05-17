namespace SensitiveFlow.Audit.EFCore.Encryption;

/// <summary>
/// Represents an audit record with at-rest encryption for sensitive fields.
/// </summary>
public class EncryptedAuditRecord
{
    /// <summary>
    /// Gets or sets the audit record ID.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// Gets or sets the data subject ID (typically not encrypted for query performance).
    /// </summary>
    public string? DataSubjectId { get; set; }

    /// <summary>
    /// Gets or sets the entity type name (typically not encrypted for query performance).
    /// </summary>
    public string? Entity { get; set; }

    /// <summary>
    /// Gets or sets the field name (typically not encrypted for query performance).
    /// </summary>
    public string? Field { get; set; }

    /// <summary>
    /// Gets or sets the encrypted operation details (ciphertext).
    /// </summary>
    public string? EncryptedDetails { get; set; }

    /// <summary>
    /// Gets or sets the encryption key version identifier.
    /// </summary>
    public int EncryptionKeyVersion { get; set; }

    /// <summary>
    /// Gets or sets the encryption algorithm used (e.g., "AES-256-GCM").
    /// </summary>
    public string? EncryptionAlgorithm { get; set; }

    /// <summary>
    /// Gets or sets the encryption initialization vector (IV) in Base64.
    /// </summary>
    public string? EncryptionIv { get; set; }

    /// <summary>
    /// Gets or sets the timestamp when the record was encrypted.
    /// </summary>
    public DateTime EncryptedAt { get; set; }

    /// <summary>
    /// Gets or sets the timestamp of the original audit operation.
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// Gets or sets the actor ID (typically not encrypted).
    /// </summary>
    public string? ActorId { get; set; }

    /// <summary>
    /// Determines whether this record's sensitive data is currently encrypted.
    /// </summary>
    /// <returns>True if encrypted data is present.</returns>
    public bool IsEncrypted()
    {
        return !string.IsNullOrEmpty(EncryptedDetails) && EncryptionKeyVersion > 0;
    }
}
