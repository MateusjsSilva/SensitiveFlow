using SensitiveFlow.Core.Enums;
using SensitiveFlow.Core.Models;

namespace SensitiveFlow.TestKit;

/// <summary>
/// Fluent builder for concise <see cref="AuditRecord"/> creation in tests.
/// </summary>
public sealed class AuditRecordBuilder
{
    private Guid _id = Guid.NewGuid();
    private string _dataSubjectId = "subject-1";
    private string _entity = "Entity";
    private string _field = "Field";
    private AuditOperation _operation = AuditOperation.Access;
    private DateTimeOffset _timestamp = DateTimeOffset.UtcNow;
    private string? _actorId;
    private string? _ipAddressToken;
    private string? _details;
    private string? _previousRecordHash;
    private string? _currentRecordHash;

    public AuditRecordBuilder WithId(Guid id)
    {
        _id = id;
        return this;
    }

    public AuditRecordBuilder WithDataSubjectId(string dataSubjectId)
    {
        _dataSubjectId = dataSubjectId;
        return this;
    }

    public AuditRecordBuilder WithEntity(string entity)
    {
        _entity = entity;
        return this;
    }

    public AuditRecordBuilder WithField(string field)
    {
        _field = field;
        return this;
    }

    public AuditRecordBuilder WithOperation(AuditOperation operation)
    {
        _operation = operation;
        return this;
    }

    public AuditRecordBuilder WithTimestamp(DateTimeOffset timestamp)
    {
        _timestamp = timestamp;
        return this;
    }

    public AuditRecordBuilder WithActorId(string? actorId)
    {
        _actorId = actorId;
        return this;
    }

    public AuditRecordBuilder WithIpAddressToken(string? ipAddressToken)
    {
        _ipAddressToken = ipAddressToken;
        return this;
    }

    public AuditRecordBuilder WithDetails(string? details)
    {
        _details = details;
        return this;
    }

    public AuditRecordBuilder WithPreviousRecordHash(string? previousRecordHash)
    {
        _previousRecordHash = previousRecordHash;
        return this;
    }

    public AuditRecordBuilder WithCurrentRecordHash(string? currentRecordHash)
    {
        _currentRecordHash = currentRecordHash;
        return this;
    }

    /// <summary>Builds the configured <see cref="AuditRecord"/>.</summary>
    public AuditRecord Build() => new()
    {
        Id = _id,
        DataSubjectId = _dataSubjectId,
        Entity = _entity,
        Field = _field,
        Operation = _operation,
        Timestamp = _timestamp,
        ActorId = _actorId,
        IpAddressToken = _ipAddressToken,
        Details = _details,
        PreviousRecordHash = _previousRecordHash,
        CurrentRecordHash = _currentRecordHash
    };
}
