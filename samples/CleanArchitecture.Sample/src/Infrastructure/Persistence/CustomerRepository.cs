using CleanArchitecture.Sample.Application.Abstractions;
using CleanArchitecture.Sample.Domain;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Sample.Infrastructure.Persistence;

/// <summary>
/// EF Core adapter for <see cref="ICustomerRepository"/>. The
/// SensitiveDataAuditInterceptor attached to the DbContext options does the
/// audit work transparently — no per-method instrumentation in this class.
/// </summary>
internal sealed class CustomerRepository(AppDbContext db) : ICustomerRepository
{
    public Task<Customer?> GetByDataSubjectIdAsync(string dataSubjectId, CancellationToken cancellationToken)
        => db.Customers.FirstOrDefaultAsync(c => c.DataSubjectId == dataSubjectId, cancellationToken);

    public async Task<IReadOnlyList<Customer>> ListAsync(int take, CancellationToken cancellationToken)
    {
        var clamped = Math.Clamp(take, 1, 100);
        // SQLite doesn't support DateTimeOffset in ORDER BY — Id is monotonic with inserts.
        return await db.Customers
            .OrderByDescending(c => c.Id)
            .Take(clamped)
            .ToListAsync(cancellationToken);
    }

    public Task AddAsync(Customer customer, CancellationToken cancellationToken)
    {
        db.Customers.Add(customer);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
        => db.SaveChangesAsync(cancellationToken);
}
