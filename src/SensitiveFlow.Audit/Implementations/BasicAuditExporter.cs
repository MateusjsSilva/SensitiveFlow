using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Parquet;
using Parquet.Schema;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Models;

namespace SensitiveFlow.Audit.Implementations;

/// <summary>
/// Audit exporter supporting CSV, JSON, and Parquet.
/// </summary>
public sealed class BasicAuditExporter : IAuditExporter
{
    /// <inheritdoc />
    public async Task<string> ExportAsCsvAsync(
        IAsyncEnumerable<AuditRecord> records,
        bool includeHash = true,
        CancellationToken cancellationToken = default)
    {
        var sb = new StringBuilder();

        // Write header
        var headers = new List<string>
        {
            "Id", "DataSubjectId", "Entity", "Field", "Operation", "Timestamp",
            "ActorId", "IpAddressToken", "Details"
        };
        if (includeHash)
        {
            headers.Add("PreviousRecordHash");
            headers.Add("CurrentRecordHash");
        }

        sb.AppendLine(string.Join(",", headers.Select(CsvEscape)));

        // Write records
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            var values = new List<string>
            {
                record.Id.ToString(),
                record.DataSubjectId,
                record.Entity,
                record.Field,
                record.Operation.ToString(),
                record.Timestamp.ToString("O"),
                record.ActorId ?? string.Empty,
                record.IpAddressToken ?? string.Empty,
                record.Details ?? string.Empty
            };
            if (includeHash)
            {
                values.Add(record.PreviousRecordHash ?? string.Empty);
                values.Add(record.CurrentRecordHash ?? string.Empty);
            }

            sb.AppendLine(string.Join(",", values.Select(CsvEscape)));
        }

        return sb.ToString();
    }

    /// <inheritdoc />
    public async Task<string> ExportAsJsonAsync(
        IAsyncEnumerable<AuditRecord> records,
        bool prettyPrint = true,
        bool includeHash = true,
        CancellationToken cancellationToken = default)
    {
        var recordList = new List<AuditRecord>();

        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            recordList.Add(record);
        }

        var options = new JsonSerializerOptions
        {
            WriteIndented = prettyPrint,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        if (!includeHash)
        {
            // Create clean records without hash fields
            var cleanRecords = recordList.Select(r => new
            {
                r.Id,
                r.DataSubjectId,
                r.Entity,
                r.Field,
                r.Operation,
                r.Timestamp,
                r.ActorId,
                r.IpAddressToken,
                r.Details
            }).ToList();

            return JsonSerializer.Serialize(cleanRecords, options);
        }

        return JsonSerializer.Serialize(recordList, options);
    }

    /// <inheritdoc />
    public async Task ExportAsParquetAsync(
        IAsyncEnumerable<AuditRecord> records,
        string outputPath,
        bool includeHash = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        cancellationToken.ThrowIfCancellationRequested();

        var columns = new (DataField Field, Func<AuditRecord, string?> Read)[]
        {
            (new DataField<string>("Id", false), record => record.Id.ToString()),
            (new DataField<string>("DataSubjectId", false), record => record.DataSubjectId),
            (new DataField<string>("Entity", false), record => record.Entity),
            (new DataField<string>("Field", false), record => record.Field),
            (new DataField<string>("Operation", false), record => record.Operation.ToString()),
            (new DataField<string>("Timestamp", false), record => record.Timestamp.ToString("O", CultureInfo.InvariantCulture)),
            (new DataField<string>("ActorId", true), record => record.ActorId),
            (new DataField<string>("IpAddressToken", true), record => record.IpAddressToken),
            (new DataField<string>("Details", true), record => record.Details),
            (new DataField<string>("PreviousRecordHash", true), record => record.PreviousRecordHash),
            (new DataField<string>("CurrentRecordHash", true), record => record.CurrentRecordHash)
        };
        if (!includeHash)
        {
            columns = columns[..^2];
        }

        var fullPath = Path.GetFullPath(outputPath);
        var temporaryPath = Path.Combine(Path.GetDirectoryName(fullPath)!, $".sensitiveflow-{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                var schema = new ParquetSchema(columns.Select(column => column.Field));
                await using var writer = await ParquetWriter.CreateAsync(schema, output, cancellationToken: cancellationToken);
                const int rowGroupSize = 4096;
                var batch = new List<AuditRecord>(rowGroupSize);
                await foreach (var record in records.WithCancellation(cancellationToken).ConfigureAwait(false))
                {
                    batch.Add(record);
                    if (batch.Count == rowGroupSize)
                    {
                        await WriteParquetRowGroupAsync(writer, columns, batch, cancellationToken).ConfigureAwait(false);
                        batch.Clear();
                    }
                }

                if (batch.Count > 0)
                {
                    await WriteParquetRowGroupAsync(writer, columns, batch, cancellationToken).ConfigureAwait(false);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private static async Task WriteParquetRowGroupAsync(
        ParquetWriter writer,
        IReadOnlyList<(DataField Field, Func<AuditRecord, string?> Read)> columns,
        IReadOnlyList<AuditRecord> batch,
        CancellationToken cancellationToken)
    {
        using var group = writer.CreateRowGroup();
        foreach (var (field, read) in columns)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await group.WriteAsync(field, batch.Select(read).ToArray()).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Streams records as CSV to <paramref name="output"/>. Use this overload for large
    /// datasets — unlike <see cref="ExportAsCsvAsync(IAsyncEnumerable{AuditRecord}, bool, CancellationToken)"/>,
    /// it never materialises the full output in memory.
    /// </summary>
    public async Task ExportAsCsvToStreamAsync(
        IAsyncEnumerable<AuditRecord> records,
        Stream output,
        bool includeHash = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(output);

        // leaveOpen: true so the caller still owns the stream and can choose to flush/close.
        await using var writer = new StreamWriter(output, leaveOpen: true);

        var headers = new List<string>
        {
            "Id", "DataSubjectId", "Entity", "Field", "Operation", "Timestamp",
            "ActorId", "IpAddressToken", "Details"
        };
        if (includeHash)
        {
            headers.Add("PreviousRecordHash");
            headers.Add("CurrentRecordHash");
        }
        await writer.WriteLineAsync(string.Join(",", headers.Select(CsvEscape))).ConfigureAwait(false);

        await foreach (var record in records.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            var values = new List<string>
            {
                record.Id.ToString(),
                record.DataSubjectId,
                record.Entity,
                record.Field,
                record.Operation.ToString(),
                record.Timestamp.ToString("O"),
                record.ActorId ?? string.Empty,
                record.IpAddressToken ?? string.Empty,
                record.Details ?? string.Empty
            };
            if (includeHash)
            {
                values.Add(record.PreviousRecordHash ?? string.Empty);
                values.Add(record.CurrentRecordHash ?? string.Empty);
            }
            await writer.WriteLineAsync(string.Join(",", values.Select(CsvEscape))).ConfigureAwait(false);
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Streams records as a JSON array to <paramref name="output"/>. Prefer this overload over
    /// <see cref="ExportAsJsonAsync(IAsyncEnumerable{AuditRecord}, bool, bool, CancellationToken)"/>
    /// for datasets that don't fit comfortably in memory.
    /// </summary>
    public async Task ExportAsJsonToStreamAsync(
        IAsyncEnumerable<AuditRecord> records,
        Stream output,
        bool includeHash = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(output);

        // Utf8JsonWriter writes a streaming JSON array. We open '[', emit each record, then ']'.
        // Indented = false to minimise byte count; callers wanting prettyPrint can wrap the output.
        await using var jsonWriter = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = false });

        jsonWriter.WriteStartArray();
        await foreach (var record in records.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            jsonWriter.WriteStartObject();
            jsonWriter.WriteString("id", record.Id.ToString());
            jsonWriter.WriteString("dataSubjectId", record.DataSubjectId);
            jsonWriter.WriteString("entity", record.Entity);
            jsonWriter.WriteString("field", record.Field);
            jsonWriter.WriteString("operation", record.Operation.ToString());
            jsonWriter.WriteString("timestamp", record.Timestamp.ToString("O"));
            if (record.ActorId is not null)
            {
                jsonWriter.WriteString("actorId", record.ActorId);
            }
            if (record.IpAddressToken is not null)
            {
                jsonWriter.WriteString("ipAddressToken", record.IpAddressToken);
            }
            if (record.Details is not null)
            {
                jsonWriter.WriteString("details", record.Details);
            }
            if (includeHash)
            {
                if (record.PreviousRecordHash is not null)
                {
                    jsonWriter.WriteString("previousRecordHash", record.PreviousRecordHash);
                }
                if (record.CurrentRecordHash is not null)
                {
                    jsonWriter.WriteString("currentRecordHash", record.CurrentRecordHash);
                }
            }
            jsonWriter.WriteEndObject();
            // Flush periodically so callers see progressive output rather than one big buffer dump.
            await jsonWriter.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        jsonWriter.WriteEndArray();
        await jsonWriter.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public IDictionary<string, object?> RecordToDictionary(
        AuditRecord record,
        bool includeHash = true)
    {
        var dict = new Dictionary<string, object?>
        {
            { "Id", record.Id },
            { "DataSubjectId", record.DataSubjectId },
            { "Entity", record.Entity },
            { "Field", record.Field },
            { "Operation", record.Operation.ToString() },
            { "Timestamp", record.Timestamp.ToString("O") },
            { "ActorId", record.ActorId },
            { "IpAddressToken", record.IpAddressToken },
            { "Details", record.Details }
        };

        if (includeHash)
        {
            dict["PreviousRecordHash"] = record.PreviousRecordHash;
            dict["CurrentRecordHash"] = record.CurrentRecordHash;
        }

        return dict;
    }

    private static string CsvEscape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }
}
