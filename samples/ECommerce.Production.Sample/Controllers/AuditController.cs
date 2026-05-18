using Microsoft.AspNetCore.Mvc;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Models;

namespace ECommerce.Production.Sample.Controllers;

/// <summary>
/// Read-only access to the audit trail produced by the SensitiveFlow interceptor.
/// Every write to a property annotated with [PersonalData] or [SensitiveData]
/// emits one row here, correlated to the customer (data subject).
/// </summary>
[ApiController]
[Route("api/audit")]
public class AuditController : ControllerBase
{
    private readonly IAuditStore _audit;

    /// <summary>Initializes a new instance of <see cref="AuditController"/>.</summary>
    public AuditController(IAuditStore audit)
    {
        _audit = audit;
    }

    /// <summary>
    /// Lists audit records, newest first. Use this to verify that customer/order
    /// mutations are being captured by the interceptor.
    /// </summary>
    /// <param name="entity">Optional entity-name filter (e.g. <c>Customer</c>, <c>Order</c>).</param>
    /// <param name="operation">Optional operation filter: <c>Create</c>, <c>Update</c>, <c>Delete</c>, <c>Access</c>.</param>
    /// <param name="skip">Pagination offset (default 0).</param>
    /// <param name="take">Page size (default 50, max 500).</param>
    /// <returns>List of audit records ordered by timestamp descending.</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AuditRecord>>> List(
        [FromQuery] string? entity = null,
        [FromQuery] string? operation = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50)
    {
        take = Math.Min(Math.Max(take, 1), 500);

        var query = new AuditQuery()
            .WithPagination(skip, take)
            .OrderByProperty(nameof(AuditRecord.Timestamp), descending: true);

        if (!string.IsNullOrWhiteSpace(entity))
        {
            query.ByEntity(entity);
        }
        if (!string.IsNullOrWhiteSpace(operation))
        {
            query.ByOperation(operation);
        }

        var records = await _audit.QueryAsync(query, HttpContext.RequestAborted);
        return Ok(records);
    }

    /// <summary>
    /// Lists every audit row tied to a single data subject (customer id).
    /// Use this for GDPR/LGPD "right of access" responses.
    /// </summary>
    /// <param name="dataSubjectId">The customer id used when the record was emitted.</param>
    /// <param name="skip">Pagination offset.</param>
    /// <param name="take">Page size (default 100, max 500).</param>
    [HttpGet("data-subject/{dataSubjectId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AuditRecord>>> ByDataSubject(
        string dataSubjectId,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 100)
    {
        take = Math.Min(Math.Max(take, 1), 500);
        var records = await _audit.QueryByDataSubjectAsync(
            dataSubjectId, from: null, to: null, skip, take, HttpContext.RequestAborted);
        return Ok(records);
    }
}
