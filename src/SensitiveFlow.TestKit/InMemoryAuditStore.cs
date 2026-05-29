using System.Collections.Concurrent;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Models;

namespace SensitiveFlow.TestKit;

/// <summary>
/// Thread-safe in-memory <see cref="IAuditStore"/> for unit and integration-style tests.
/// Records are kept only in process memory and are lost when the process exits.
/// </summary>
public sealed class InMemoryAuditStore : IAuditStore
{
    private readonly ConcurrentBag<AuditRecord> _records = new();

    /// <summary>Gets a point-in-time snapshot of all stored records.</summary>
    public IReadOnlyList<AuditRecord> Records => _records.ToArray();

    /// <inheritdoc />
    public Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        _records.Add(record);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AuditRecord>> QueryAsync(
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default)
    {
        var result = Filter(_records, from, to)
            .OrderBy(r => r.Timestamp)
            .Skip(skip)
            .Take(take)
            .ToList();

        return Task.FromResult<IReadOnlyList<AuditRecord>>(result);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AuditRecord>> QueryByDataSubjectAsync(
        string dataSubjectId,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataSubjectId);

        var result = Filter(_records, from, to)
            .Where(r => r.DataSubjectId == dataSubjectId)
            .OrderBy(r => r.Timestamp)
            .Skip(skip)
            .Take(take)
            .ToList();

        return Task.FromResult<IReadOnlyList<AuditRecord>>(result);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var result = _records.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(query.Entity))
        {
            result = result.Where(r => r.Entity == query.Entity);
        }

        if (!string.IsNullOrWhiteSpace(query.Operation)
            && Enum.TryParse<AuditOperation>(query.Operation, ignoreCase: true, out var operation))
        {
            result = result.Where(r => r.Operation == operation);
        }

        if (!string.IsNullOrWhiteSpace(query.ActorId))
        {
            result = result.Where(r => r.ActorId == query.ActorId);
        }

        if (!string.IsNullOrWhiteSpace(query.DataSubjectId))
        {
            result = result.Where(r => r.DataSubjectId == query.DataSubjectId);
        }

        if (!string.IsNullOrWhiteSpace(query.Field))
        {
            result = result.Where(r => r.Field == query.Field);
        }

        result = Filter(result, query.From, query.To);

        result = query.OrderByDescending
            ? result.OrderByDescending(GetOrderByValue)
            : result.OrderBy(GetOrderByValue);

        return Task.FromResult<IReadOnlyList<AuditRecord>>(result.Skip(query.Skip).Take(query.Take).ToList());

        object GetOrderByValue(AuditRecord record) => query.OrderBy switch
        {
            "Timestamp" => record.Timestamp,
            "DataSubjectId" => record.DataSubjectId,
            "Entity" => record.Entity,
            "Field" => record.Field,
            "Operation" => record.Operation.ToString(),
            _ => record.Timestamp
        };
    }

    /// <summary>Clears all stored records.</summary>
    public void Clear()
    {
        while (_records.TryTake(out _))
        {
        }
    }

    private static IEnumerable<AuditRecord> Filter(
        IEnumerable<AuditRecord> records,
        DateTimeOffset? from,
        DateTimeOffset? to)
    {
        if (from.HasValue)
        {
            records = records.Where(r => r.Timestamp >= from.Value);
        }

        if (to.HasValue)
        {
            records = records.Where(r => r.Timestamp <= to.Value);
        }

        return records;
    }
}
