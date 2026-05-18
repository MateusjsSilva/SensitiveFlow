using System.Text;
using System.Text.Json;
using SensitiveFlow.Anonymization.Export;

namespace SensitiveFlow.Anonymization.Streaming;

/// <summary>
/// Exports large data sets as streams with buffering and format support.
/// </summary>
public class StreamingExporter
{
    private readonly StreamingExportOptions _options;
    private readonly IDataSubjectExporter _exporter;

    /// <summary>
    /// Initializes a new instance of the <see cref="StreamingExporter"/> class.
    /// </summary>
    /// <param name="options">Streaming configuration.</param>
    /// <param name="exporter">Base exporter for entity transformation.</param>
    public StreamingExporter(StreamingExportOptions options, IDataSubjectExporter exporter)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (exporter == null)
        {
            throw new ArgumentNullException(nameof(exporter));
        }

        options.Validate();
        _options = options;
        _exporter = exporter;
    }

    /// <summary>
    /// Streams export of entities to the given writer, yielding periodically to prevent memory buildup.
    /// </summary>
    /// <param name="entities">Entities to export.</param>
    /// <param name="writer">Text writer for output.</param>
    /// <param name="entityTypeName">Optional entity type name for CSV headers.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task StreamExportAsync(
        IAsyncEnumerable<object> entities,
        TextWriter writer,
        string? entityTypeName = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(writer);

        if (_options.Format == ExportFormat.Csv)
        {
            await StreamCsvExportAsync(entities, writer, entityTypeName, cancellationToken);
        }
        else
        {
            await StreamJsonExportAsync(entities, writer, cancellationToken);
        }
    }

    private async Task StreamJsonExportAsync(
        IAsyncEnumerable<object> entities,
        TextWriter writer,
        CancellationToken cancellationToken)
    {
        await writer.WriteLineAsync("[");

        var recordCount = 0;
        await foreach (var entity in entities.WithCancellation(cancellationToken))
        {
            if (recordCount > 0)
            {
                await writer.WriteLineAsync(",");
            }

            var exported = _exporter.Export(entity);
            var json = JsonSerializer.Serialize(exported);
            await writer.WriteAsync(json);

            recordCount++;

            if (recordCount % _options.BufferSize == 0)
            {
                await writer.FlushAsync();
            }
        }

        await writer.WriteLineAsync();
        await writer.WriteLineAsync("]");
        await writer.FlushAsync();
    }

    private async Task StreamCsvExportAsync(
        IAsyncEnumerable<object> entities,
        TextWriter writer,
        string? entityTypeName,
        CancellationToken cancellationToken)
    {
        var firstRecord = true;
        var columnNames = new List<string>();

        await foreach (var entity in entities.WithCancellation(cancellationToken))
        {
            var exported = _exporter.Export(entity);

            if (firstRecord)
            {
                columnNames.AddRange(exported.Keys);
                await WriteCsvHeaderAsync(writer, columnNames);
                firstRecord = false;
            }

            await WriteCsvRowAsync(writer, exported, columnNames);

            if (columnNames.Count % _options.BufferSize == 0)
            {
                await writer.FlushAsync();
            }
        }

        await writer.FlushAsync();
    }

    private static async Task WriteCsvHeaderAsync(TextWriter writer, IEnumerable<string> headers)
    {
        var headerLine = string.Join(",", headers.Select(EscapeCsvValue));
        await writer.WriteLineAsync(headerLine);
    }

    private static async Task WriteCsvRowAsync(TextWriter writer, IReadOnlyDictionary<string, object?> data, IEnumerable<string> columnNames)
    {
        var values = columnNames.Select(col => EscapeCsvValue(data.TryGetValue(col, out var val) ? val?.ToString() ?? "" : ""));
        var rowLine = string.Join(",", values);
        await writer.WriteLineAsync(rowLine);
    }

    private static string EscapeCsvValue(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        if (value!.Contains(',', StringComparison.Ordinal) || value.Contains('"', StringComparison.Ordinal) || value.Contains('\n', StringComparison.Ordinal))
        {
            return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return value;
    }
}
