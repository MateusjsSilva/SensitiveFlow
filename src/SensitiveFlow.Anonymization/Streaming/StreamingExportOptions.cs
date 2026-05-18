namespace SensitiveFlow.Anonymization.Streaming;

/// <summary>
/// Configuration for streaming large exports to handle gigabytes of data efficiently.
/// </summary>
public class StreamingExportOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether streaming is enabled (default: true).
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the number of records to buffer before yielding (default: 1000).
    /// </summary>
    public int BufferSize { get; set; } = 1000;

    /// <summary>
    /// Gets or sets the maximum memory usage in megabytes before forcing a flush (default: 50 MB).
    /// </summary>
    public int MaxMemoryMb { get; set; } = 50;

    /// <summary>
    /// Gets or sets the export format: json or csv (default: json).
    /// </summary>
    public ExportFormat Format { get; set; } = ExportFormat.Json;

    /// <summary>
    /// Validates the options.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when configuration is invalid.</exception>
    public void Validate()
    {
        if (BufferSize <= 0)
        {
            throw new ArgumentException("BufferSize must be greater than zero.", nameof(BufferSize));
        }

        if (MaxMemoryMb <= 0)
        {
            throw new ArgumentException("MaxMemoryMb must be greater than zero.", nameof(MaxMemoryMb));
        }
    }
}

/// <summary>
/// Export format options.
/// </summary>
public enum ExportFormat
{
    /// <summary>
    /// JSON Lines format (one JSON object per line).
    /// </summary>
    Json = 0,

    /// <summary>
    /// CSV format with headers.
    /// </summary>
    Csv = 1
}
