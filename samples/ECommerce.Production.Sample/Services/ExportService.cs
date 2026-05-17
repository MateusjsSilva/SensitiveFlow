using ECommerce.Production.Sample.Infrastructure;
using ECommerce.Production.Sample.Models;
using Microsoft.EntityFrameworkCore;
using SensitiveFlow.Anonymization;
using SensitiveFlow.Audit.EFCore;

namespace ECommerce.Production.Sample.Services;

/// <summary>
/// Service handling GDPR data export and erasure requests.
/// </summary>
public class ExportService
{
    private readonly ECommerceDbContext _context;
    private readonly ExportDeltaTracker _deltaTracker;
    private readonly AnonymizationValidator _validator;
    private readonly ILogger<ExportService> _logger;

    /// <summary>Initializes a new instance of the <see cref="ExportService"/> class.</summary>
    public ExportService(
        ECommerceDbContext context,
        ExportDeltaTracker deltaTracker,
        AnonymizationValidator validator,
        ILogger<ExportService> logger)
    {
        _context = context;
        _deltaTracker = deltaTracker;
        _validator = validator;
        _logger = logger;
    }

    /// <summary>
    /// Export all data for a data subject (GDPR right to portability).
    /// </summary>
    /// <param name="customerId">The customer ID (data subject).</param>
    /// <returns>Exported data containing customer, orders, and audit trail.</returns>
    public async Task<DataSubjectExport> ExportAsync(string customerId)
    {
        _logger.LogInformation("Exporting data for subject {SubjectId}", customerId);

        var customer = await _context.Customers
            .Include(c => c.Orders)
            .ThenInclude(o => o.Items)
            .FirstOrDefaultAsync(c => c.Id == customerId);

        if (customer == null)
            throw new InvalidOperationException($"Customer {customerId} not found");

        // Get audit records
        var auditRecords = await _context.AuditRecords
            .Where(a => a.DataSubjectId == customerId)
            .OrderBy(a => a.Timestamp)
            .ToListAsync();

        var export = new DataSubjectExport
        {
            DataSubjectId = customerId,
            ExportedAt = DateTime.UtcNow,
            Customer = customer,
            Orders = customer.Orders.Where(o => o.DeletedAt == null).ToList(),
            AuditRecords = auditRecords,
            TotalRecords = 1 + customer.Orders.Count + auditRecords.Count
        };

        _logger.LogInformation("Exported {RecordCount} records for subject {SubjectId}",
            export.TotalRecords, customerId);

        return export;
    }

    /// <summary>
    /// Anonymize all data for a data subject (GDPR right to erasure).
    /// </summary>
    /// <param name="customerId">The customer ID (data subject).</param>
    public async Task AnonymizeAsync(string customerId)
    {
        _logger.LogWarning("Anonymizing data for subject {SubjectId}", customerId);

        var customer = await _context.Customers
            .Include(c => c.Orders)
            .FirstOrDefaultAsync(c => c.Id == customerId);

        if (customer == null)
            throw new InvalidOperationException($"Customer {customerId} not found");

        // Anonymize customer data
        customer.FullName = "ANONYMIZED";
        customer.Email = $"anon-{Guid.NewGuid().ToString("N")[..8]}@example.com";
        customer.Phone = null;
        customer.Address = null;
        customer.CreditCard = null;
        customer.IsAnonymized = true;

        // Soft delete orders (keep for audit trail)
        foreach (var order in customer.Orders)
        {
            order.DeletedAt = DateTime.UtcNow;
            order.PaymentMethod = null;
        }

        _context.Customers.Update(customer);
        _context.Orders.UpdateRange(customer.Orders);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Anonymized data for subject {SubjectId}", customerId);
    }

    /// <summary>
    /// Check if incremental export is needed (changes since last export).
    /// </summary>
    /// <param name="customerId">The customer ID.</param>
    /// <returns>True if export is needed, false if no changes since last export.</returns>
    public bool NeedsExport(string customerId)
    {
        var lastSnapshot = _deltaTracker.GetLastSnapshot(customerId);
        if (!lastSnapshot.HasValue)
            return true;

        return _deltaTracker.NeedsExport(customerId, DateTime.UtcNow);
    }
}

/// <summary>
/// Data subject export result model.
/// </summary>
public class DataSubjectExport
{
    /// <summary>Gets or sets the data subject ID.</summary>
    public string DataSubjectId { get; set; } = string.Empty;

    /// <summary>Gets or sets the export timestamp.</summary>
    public DateTime ExportedAt { get; set; }

    /// <summary>Gets or sets the customer data.</summary>
    public Customer? Customer { get; set; }

    /// <summary>Gets or sets the customer's orders.</summary>
    public ICollection<Order> Orders { get; set; } = new List<Order>();

    /// <summary>Gets or sets the audit trail records.</summary>
    public ICollection<AuditRecord> AuditRecords { get; set; } = new List<AuditRecord>();

    /// <summary>Gets or sets the total number of exported records.</summary>
    public int TotalRecords { get; set; }
}
