namespace SensitiveFlow.Anonymization.AuditTrailExport;

/// <summary>
/// Exports audit trail records alongside data subject exports for compliance and forensics.
/// </summary>
public class AuditTrailExporter
{
    private readonly AuditTrailExportOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuditTrailExporter"/> class.
    /// </summary>
    /// <param name="options">Export configuration.</param>
    public AuditTrailExporter(AuditTrailExportOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        options.Validate();
        _options = options;
    }

    /// <summary>
    /// Builds an audit trail export from structured audit records.
    /// </summary>
    /// <param name="dataSubjectId">The subject identifier.</param>
    /// <param name="auditRecords">Audit records to export.</param>
    /// <returns>Structured audit trail export.</returns>
    public AuditTrailExportData BuildExport(string dataSubjectId, IEnumerable<AuditRecord> auditRecords)
    {
        if (dataSubjectId == null)
        {
            throw new ArgumentNullException(nameof(dataSubjectId));
        }

        if (auditRecords == null)
        {
            throw new ArgumentNullException(nameof(auditRecords));
        }

        var records = new List<AuditRecord>();
        var operationCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var actorCount = new HashSet<string>(StringComparer.Ordinal);
        DateTime? earliestRecord = null;
        DateTime? latestRecord = null;

        foreach (var record in auditRecords)
        {
            records.Add(record);

            var opKey = record.Operation ?? "Unknown";
            if (operationCounts.TryGetValue(opKey, out var count))
            {
                operationCounts[opKey] = count + 1;
            }
            else
            {
                operationCounts[opKey] = 1;
            }

            if (record.ActorId != null)
            {
                actorCount.Add(record.ActorId);
            }

            if (record.Timestamp.HasValue)
            {
                if (earliestRecord == null || record.Timestamp < earliestRecord)
                {
                    earliestRecord = record.Timestamp;
                }

                if (latestRecord == null || record.Timestamp > latestRecord)
                {
                    latestRecord = record.Timestamp;
                }
            }
        }

        return new AuditTrailExportData
        {
            DataSubjectId = dataSubjectId,
            Records = records,
            TotalRecords = records.Count,
            OperationCounts = operationCounts,
            UniqueActors = actorCount.Count,
            EarliestTimestamp = earliestRecord,
            LatestTimestamp = latestRecord,
            ExportedAt = DateTime.UtcNow,
            IncludeAuditDetailsInDataExport = _options.IncludeAuditDetailsInDataExport,
            RetainAuditTrailDays = _options.RetainAuditTrailDays
        };
    }

    /// <summary>
    /// Filters audit records based on date range and operation type.
    /// </summary>
    /// <param name="records">Records to filter.</param>
    /// <param name="startDate">Start date (inclusive).</param>
    /// <param name="endDate">End date (inclusive).</param>
    /// <param name="operationFilter">Optional operation type filter (null = no filter).</param>
    /// <returns>Filtered records.</returns>
    public IEnumerable<AuditRecord> FilterByDateAndOperation(
        IEnumerable<AuditRecord> records,
        DateTime startDate,
        DateTime endDate,
        string? operationFilter = null)
    {
        if (records == null)
        {
            throw new ArgumentNullException(nameof(records));
        }

        foreach (var record in records)
        {
            if (!record.Timestamp.HasValue)
            {
                continue;
            }

            var timestamp = record.Timestamp.Value;
            if (timestamp < startDate || timestamp > endDate)
            {
                continue;
            }

            if (operationFilter != null && !string.Equals(record.Operation, operationFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            yield return record;
        }
    }
}
