namespace SensitiveFlow.Audit.EFCore.Encryption;

/// <summary>
/// Configuration for transparent encryption of audit records at rest.
/// </summary>
public class EncryptionOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether encryption is enabled (default: false).
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Gets or sets the encryption algorithm: AES-256-GCM, AES-256-CBC, ChaCha20-Poly1305 (default: AES-256-GCM).
    /// </summary>
    public string Algorithm { get; set; } = "AES-256-GCM";

    /// <summary>
    /// Gets or sets the key management provider: Local, AzureKeyVault, AwsKms (default: Local).
    /// </summary>
    public string KeyProvider { get; set; } = "Local";

    /// <summary>
    /// Gets or sets the connection string or endpoint for external key providers (optional).
    /// </summary>
    public string? KeyProviderEndpoint { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to encrypt field names (default: false, impacts query performance).
    /// </summary>
    public bool EncryptFieldNames { get; set; } = false;

    /// <summary>
    /// Gets or sets the maximum number of records to encrypt in a batch operation (default: 1000).
    /// </summary>
    public int BatchSize { get; set; } = 1000;

    /// <summary>
    /// Gets or sets a value indicating whether to rotate encryption keys on schedule (default: true).
    /// </summary>
    public bool EnableKeyRotation { get; set; } = true;

    /// <summary>
    /// Gets or sets the key rotation interval (default: 90 days).
    /// </summary>
    public TimeSpan KeyRotationInterval { get; set; } = TimeSpan.FromDays(90);

    /// <summary>
    /// Validates the options.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        var validAlgorithms = new[] { "AES-256-GCM", "AES-256-CBC", "ChaCha20-Poly1305" };
        if (!validAlgorithms.Contains(Algorithm, StringComparer.Ordinal))
        {
            throw new ArgumentException($"Algorithm must be one of: {string.Join(", ", validAlgorithms)}", nameof(Algorithm));
        }

        var validProviders = new[] { "Local", "AzureKeyVault", "AwsKms" };
        if (!validProviders.Contains(KeyProvider, StringComparer.Ordinal))
        {
            throw new ArgumentException($"KeyProvider must be one of: {string.Join(", ", validProviders)}", nameof(KeyProvider));
        }

        if (BatchSize <= 0)
        {
            throw new ArgumentException("BatchSize must be greater than zero.", nameof(BatchSize));
        }

        if (KeyRotationInterval <= TimeSpan.Zero)
        {
            throw new ArgumentException("KeyRotationInterval must be greater than zero.", nameof(KeyRotationInterval));
        }
    }
}
