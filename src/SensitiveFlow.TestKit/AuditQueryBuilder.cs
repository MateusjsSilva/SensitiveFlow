using SensitiveFlow.Core.Models;

namespace SensitiveFlow.TestKit;

/// <summary>
/// Small test-oriented wrapper around <see cref="AuditQuery"/> for readable assertions and fixture setup.
/// </summary>
public sealed class AuditQueryBuilder
{
    private readonly AuditQuery _query = new();

    public AuditQueryBuilder ByEntity(string entity)
    {
        _query.ByEntity(entity);
        return this;
    }

    public AuditQueryBuilder ByOperation(string operation)
    {
        _query.ByOperation(operation);
        return this;
    }

    public AuditQueryBuilder ByActorId(string actorId)
    {
        _query.ByActorId(actorId);
        return this;
    }

    public AuditQueryBuilder ByDataSubjectId(string dataSubjectId)
    {
        _query.ByDataSubject(dataSubjectId);
        return this;
    }

    public AuditQueryBuilder ByField(string field)
    {
        _query.ByField(field);
        return this;
    }

    public AuditQueryBuilder InTimeRange(DateTimeOffset? from, DateTimeOffset? to)
    {
        _query.InTimeRange(from, to);
        return this;
    }

    public AuditQueryBuilder OrderByNewest()
    {
        _query.OrderByProperty("Timestamp", descending: true);
        return this;
    }

    public AuditQueryBuilder OrderByOldest()
    {
        _query.OrderByProperty("Timestamp", descending: false);
        return this;
    }

    public AuditQueryBuilder WithPagination(int skip, int take)
    {
        _query.WithPagination(skip, take);
        return this;
    }

    /// <summary>Returns a copy of the configured query.</summary>
    public AuditQuery Build() => _query.Clone();
}
