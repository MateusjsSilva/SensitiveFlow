using Microsoft.AspNetCore.Mvc;
using SensitiveFlow.Core.Integrity;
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
    /// Verifies the SHA-256 hash chain over the audit records.
    /// Returns whether the chain is intact and, if not, the index of the first broken link.
    /// </summary>
    /// <param name="take">Maximum records to check (default 500, max 5000).</param>
    /// <remarks>
    /// Walks the audit log in chronological order and recomputes each record's hash plus
    /// the link to the previous record. Detects deletions, modifications, and reorderings.
    /// Records produced before <c>AddAuditHashChaining()</c> was enabled will be skipped
    /// (their hashes are null, which the helper treats as "cannot verify").
    /// </remarks>
    [HttpGet("verify-chain")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<ChainVerificationResult>> VerifyChain([FromQuery] int take = 500)
    {
        take = Math.Min(Math.Max(take, 1), 5000);

        var query = new AuditQuery()
            .WithPagination(0, take)
            .OrderByProperty(nameof(AuditRecord.Timestamp), descending: false);

        var records = await _audit.QueryAsync(query, HttpContext.RequestAborted);
        var (isValid, brokenAt) = AuditRecordIntegrityHelper.VerifyAuditChain(records);

        return Ok(new ChainVerificationResult
        {
            RecordsChecked = records.Count,
            IsValid = isValid,
            BrokenAtIndex = brokenAt,
            BrokenRecordId = brokenAt >= 0 && brokenAt < records.Count ? records[brokenAt].Id : null,
        });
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

/// <summary>Result of <c>GET /api/audit/verify-chain</c>.</summary>
public sealed class ChainVerificationResult
{
    /// <summary>Number of records included in the verification.</summary>
    public int RecordsChecked { get; init; }

    /// <summary>True if every record's hash and link to the previous record is intact.</summary>
    public bool IsValid { get; init; }

    /// <summary>Index of the first record where verification failed, or -1 if the chain is intact.</summary>
    public int BrokenAtIndex { get; init; }

    /// <summary>Id of the broken record (null when the chain is intact).</summary>
    public Guid? BrokenRecordId { get; init; }
}
