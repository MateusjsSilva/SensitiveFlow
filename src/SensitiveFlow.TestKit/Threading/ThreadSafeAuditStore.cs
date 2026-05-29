using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace SensitiveFlow.TestKit.Threading;

/// <summary>
/// Thread-safe in-memory bag of arbitrary records, intended for stress-testing producer/consumer
/// scenarios in test code. Implements <see cref="ITestRecordSink"/> instead of the durable
/// <c>SensitiveFlow.Core.Interfaces.IAuditStore</c> — those have different responsibilities and
/// the same name in the same import set would cause CS0104 ambiguity for consumers using both.
/// </summary>
public sealed class ThreadSafeAuditStore : ITestRecordSink
{
    private readonly ConcurrentBag<object> _records = new();

    /// <summary>Gets all stored records (snapshot).</summary>
    public IReadOnlyList<object> GetAllRecords() => _records.ToList().AsReadOnly();

    /// <summary>Adds a record thread-safely.</summary>
    public void AddRecord(object record)
    {
        ArgumentNullException.ThrowIfNull(record);
        _records.Add(record);
    }

    /// <summary>Gets record count.</summary>
    public int RecordCount => _records.Count;

    /// <summary>Clears all records.</summary>
    public void Clear() => _records.Clear();

    /// <summary>Gets records of a specific type.</summary>
    public IEnumerable<T> GetRecordsOfType<T>()
    {
        return _records.OfType<T>();
    }
}

/// <summary>
/// Minimal record-sink contract used by <see cref="ThreadSafeAuditStore"/> and consumed by
/// TestKit fixtures. Renamed from the original <c>IAuditStore</c> to avoid colliding with the
/// production <c>SensitiveFlow.Core.Interfaces.IAuditStore</c> when both namespaces are imported.
/// </summary>
public interface ITestRecordSink
{
    /// <summary>Gets all records.</summary>
    IReadOnlyList<object> GetAllRecords();

    /// <summary>Adds a record.</summary>
    void AddRecord(object record);

    /// <summary>Gets record count.</summary>
    int RecordCount { get; }

    /// <summary>Clears all records.</summary>
    void Clear();
}
