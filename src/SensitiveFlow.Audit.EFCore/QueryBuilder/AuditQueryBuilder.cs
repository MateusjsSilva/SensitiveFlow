namespace SensitiveFlow.Audit.EFCore.QueryBuilder;

/// <summary>
/// Fluent query builder for constructing complex audit queries programmatically.
/// </summary>
public class AuditQueryBuilder
{
    private string? _dataSubjectId;
    private DateTime? _startDate;
    private DateTime? _endDate;
    private string? _entity;
    private string? _operation;
    private string? _actorId;
    private int _pageNumber = 0;
    private int _pageSize = 100;
    private string _orderBy = "Timestamp";
    private bool _descending = true;

    /// <summary>
    /// Filters by data subject ID.
    /// </summary>
    /// <param name="dataSubjectId">The subject ID.</param>
    /// <returns>This builder for chaining.</returns>
    public AuditQueryBuilder ByDataSubject(string dataSubjectId)
    {
        if (dataSubjectId == null)
        {
            throw new ArgumentNullException(nameof(dataSubjectId));
        }

        _dataSubjectId = dataSubjectId;
        return this;
    }

    /// <summary>
    /// Filters by date range.
    /// </summary>
    /// <param name="startDate">Start date (inclusive).</param>
    /// <param name="endDate">End date (inclusive).</param>
    /// <returns>This builder for chaining.</returns>
    public AuditQueryBuilder ByDateRange(DateTime startDate, DateTime endDate)
    {
        if (endDate < startDate)
        {
            throw new ArgumentException("endDate must be greater than or equal to startDate.", nameof(endDate));
        }

        _startDate = startDate;
        _endDate = endDate;
        return this;
    }

    /// <summary>
    /// Filters by entity type.
    /// </summary>
    /// <param name="entity">Entity type name.</param>
    /// <returns>This builder for chaining.</returns>
    public AuditQueryBuilder ByEntity(string entity)
    {
        if (entity == null)
        {
            throw new ArgumentNullException(nameof(entity));
        }

        _entity = entity;
        return this;
    }

    /// <summary>
    /// Filters by operation type.
    /// </summary>
    /// <param name="operation">Operation type (Create, Read, Update, Delete, etc).</param>
    /// <returns>This builder for chaining.</returns>
    public AuditQueryBuilder ByOperation(string operation)
    {
        if (operation == null)
        {
            throw new ArgumentNullException(nameof(operation));
        }

        _operation = operation;
        return this;
    }

    /// <summary>
    /// Filters by actor ID.
    /// </summary>
    /// <param name="actorId">Actor identifier.</param>
    /// <returns>This builder for chaining.</returns>
    public AuditQueryBuilder ByActor(string actorId)
    {
        if (actorId == null)
        {
            throw new ArgumentNullException(nameof(actorId));
        }

        _actorId = actorId;
        return this;
    }

    /// <summary>
    /// Sets pagination parameters.
    /// </summary>
    /// <param name="pageNumber">Zero-based page number.</param>
    /// <param name="pageSize">Records per page.</param>
    /// <returns>This builder for chaining.</returns>
    public AuditQueryBuilder WithPagination(int pageNumber, int pageSize)
    {
        if (pageNumber < 0)
        {
            throw new ArgumentException("pageNumber must be non-negative.", nameof(pageNumber));
        }

        if (pageSize <= 0)
        {
            throw new ArgumentException("pageSize must be greater than zero.", nameof(pageSize));
        }

        _pageNumber = pageNumber;
        _pageSize = pageSize;
        return this;
    }

    /// <summary>
    /// Orders by a field name.
    /// </summary>
    /// <param name="fieldName">Field to order by.</param>
    /// <param name="descending">True for descending, false for ascending.</param>
    /// <returns>This builder for chaining.</returns>
    public AuditQueryBuilder OrderBy(string fieldName, bool descending = true)
    {
        if (fieldName == null)
        {
            throw new ArgumentNullException(nameof(fieldName));
        }

        _orderBy = fieldName;
        _descending = descending;
        return this;
    }

    /// <summary>
    /// Builds the query object.
    /// </summary>
    /// <returns>Configured query object.</returns>
    public AuditQueryBuilderResult Build()
    {
        return new AuditQueryBuilderResult
        {
            DataSubjectId = _dataSubjectId,
            StartDate = _startDate,
            EndDate = _endDate,
            Entity = _entity,
            Operation = _operation,
            ActorId = _actorId,
            PageNumber = _pageNumber,
            PageSize = _pageSize,
            OrderBy = _orderBy,
            IsDescending = _descending
        };
    }
}
