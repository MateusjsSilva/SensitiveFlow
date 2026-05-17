namespace SensitiveFlow.Tool.PerformanceAnalysis;

/// <summary>
/// Benchmarks and analyzes redaction performance overhead.
/// </summary>
public class RedactionBenchmark
{
    /// <summary>
    /// Name of this benchmark run.
    /// </summary>
    public string BenchmarkName { get; set; } = null!;

    /// <summary>
    /// Test data size used (number of records).
    /// </summary>
    public int DataSize { get; set; }

    /// <summary>
    /// Number of sensitive fields per record.
    /// </summary>
    public int SensitiveFieldCount { get; set; }

    /// <summary>
    /// Time taken to process without redaction (milliseconds).
    /// </summary>
    public long BaselineTimeMs { get; set; }

    /// <summary>
    /// Time taken to process with redaction enabled (milliseconds).
    /// </summary>
    public long RedactionTimeMs { get; set; }

    /// <summary>
    /// Additional overhead as percentage.
    /// </summary>
    public decimal OverheadPercentage => BaselineTimeMs > 0
        ? ((RedactionTimeMs - BaselineTimeMs) * 100m) / BaselineTimeMs
        : 0;

    /// <summary>
    /// Time per record without redaction (microseconds).
    /// </summary>
    public decimal TimePerRecordBaseline => DataSize > 0
        ? (BaselineTimeMs * 1000m) / DataSize
        : 0;

    /// <summary>
    /// Time per record with redaction (microseconds).
    /// </summary>
    public decimal TimePerRecordWithRedaction => DataSize > 0
        ? (RedactionTimeMs * 1000m) / DataSize
        : 0;

    /// <summary>
    /// Throughput without redaction (records per second).
    /// </summary>
    public decimal ThroughputBaseline => BaselineTimeMs > 0
        ? (DataSize * 1000m) / BaselineTimeMs
        : 0;

    /// <summary>
    /// Throughput with redaction (records per second).
    /// </summary>
    public decimal ThroughputWithRedaction => RedactionTimeMs > 0
        ? (DataSize * 1000m) / RedactionTimeMs
        : 0;

    /// <summary>
    /// Timestamp when benchmark was run.
    /// </summary>
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Performance characteristics summary.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// Performance recommendations.
    /// </summary>
    public List<string> Recommendations { get; set; } = new();

    /// <summary>
    /// Generates a human-readable summary.
    /// </summary>
    public string GenerateSummary()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Benchmark: {BenchmarkName}");
        sb.AppendLine($"Data Size: {DataSize:N0} records");
        sb.AppendLine($"Sensitive Fields per Record: {SensitiveFieldCount}");
        sb.AppendLine();
        sb.AppendLine($"Baseline (no redaction): {BaselineTimeMs}ms");
        sb.AppendLine($"With Redaction: {RedactionTimeMs}ms");
        sb.AppendLine($"Overhead: {OverheadPercentage:F2}%");
        sb.AppendLine();
        sb.AppendLine($"Time per record (baseline): {TimePerRecordBaseline:F2}μs");
        sb.AppendLine($"Time per record (redaction): {TimePerRecordWithRedaction:F2}μs");
        sb.AppendLine();
        sb.AppendLine($"Throughput (baseline): {ThroughputBaseline:F0} records/sec");
        sb.AppendLine($"Throughput (redaction): {ThroughputWithRedaction:F0} records/sec");

        return sb.ToString();
    }

    /// <summary>
    /// Determines performance impact level.
    /// </summary>
    public string GetPerformanceImpactLevel()
    {
        if (OverheadPercentage < 5)
        {
            return "Negligible";
        }
        if (OverheadPercentage < 15)
        {
            return "Low";
        }
        if (OverheadPercentage < 50)
        {
            return "Moderate";
        }
        if (OverheadPercentage < 100)
        {
            return "High";
        }
        return "Critical";
    }
}

/// <summary>
/// Configuration for running redaction benchmarks.
/// </summary>
public class BenchmarkOptions
{
    /// <summary>
    /// Number of records to test with.
    /// </summary>
    public int DataSize { get; set; } = 10000;

    /// <summary>
    /// Number of sensitive fields per record.
    /// </summary>
    public int SensitiveFieldCount { get; set; } = 5;

    /// <summary>
    /// Number of iterations to run.
    /// </summary>
    public int Iterations { get; set; } = 3;

    /// <summary>
    /// Whether to warm up before benchmarking.
    /// </summary>
    public bool WarmUp { get; set; } = true;

    /// <summary>
    /// Number of warmup iterations.
    /// </summary>
    public int WarmUpIterations { get; set; } = 1;

    /// <summary>
    /// Redaction modes to test.
    /// </summary>
    public List<string> RedactionModesToTest { get; set; } = new() { "Mask", "Redact", "Omit", "Pseudonymize" };

    /// <summary>
    /// Whether to measure memory usage.
    /// </summary>
    public bool MeasureMemory { get; set; } = true;

    /// <summary>
    /// Output format for results (json, csv, markdown).
    /// </summary>
    public string OutputFormat { get; set; } = "markdown";

    /// <summary>
    /// Validates configuration consistency.
    /// </summary>
    public void Validate()
    {
        if (DataSize < 1)
        {
            throw new InvalidOperationException("DataSize must be at least 1.");
        }
        if (SensitiveFieldCount < 1)
        {
            throw new InvalidOperationException("SensitiveFieldCount must be at least 1.");
        }
        if (Iterations < 1)
        {
            throw new InvalidOperationException("Iterations must be at least 1.");
        }

        var validFormats = new[] { "json", "csv", "markdown" };
        if (!validFormats.Contains(OutputFormat.ToLowerInvariant()))
        {
            throw new InvalidOperationException(
                $"Invalid OutputFormat. Must be one of: {string.Join(", ", validFormats)}");
        }
    }
}
