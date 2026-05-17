namespace SensitiveFlow.Audit.EFCore.QueryBuilder;

/// <summary>
/// Result of building an audit query.
/// </summary>
public class AuditQueryBuilderResult
{
    /// <summary>
    /// Gets or sets the data subject ID filter.
    /// </summary>
    public string? DataSubjectId { get; set; }

    /// <summary>
    /// Gets or sets the start date filter.
    /// </summary>
    public DateTime? StartDate { get; set; }

    /// <summary>
    /// Gets or sets the end date filter.
    /// </summary>
    public DateTime? EndDate { get; set; }

    /// <summary>
    /// Gets or sets the entity type filter.
    /// </summary>
    public string? Entity { get; set; }

    /// <summary>
    /// Gets or sets the operation type filter.
    /// </summary>
    public string? Operation { get; set; }

    /// <summary>
    /// Gets or sets the actor ID filter.
    /// </summary>
    public string? ActorId { get; set; }

    /// <summary>
    /// Gets or sets the page number (zero-based).
    /// </summary>
    public int PageNumber { get; set; }

    /// <summary>
    /// Gets or sets the page size (records per page).
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    /// Gets or sets the field to order by.
    /// </summary>
    public string OrderBy { get; set; } = "Timestamp";

    /// <summary>
    /// Gets or sets whether to order in descending order.
    /// </summary>
    public bool IsDescending { get; set; }
}
