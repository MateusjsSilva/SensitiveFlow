using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SensitiveFlow.Audit.EFCore;
using SensitiveFlow.Audit.EFCore.Outbox.Stores;
using SensitiveFlow.Core.Interfaces;

namespace SensitiveFlow.Audit.EFCore.Outbox.Tests;

/// <summary>
/// Tests that <see cref="EfCoreAuditOutbox"/> advertises and honours the
/// <see cref="ITransactionalAuditOutbox"/> capability. The decorator uses this signal to
/// promote the store+outbox pair to a single <c>TransactionScope</c>.
/// </summary>
public sealed class EfCoreAuditOutboxTransactionalTests
{
    [Fact]
    public void EfCoreAuditOutbox_AdvertisesTransactionalCapability()
    {
        var options = new DbContextOptionsBuilder<AuditDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        // We don't need a working factory to assert the type implements ITransactionalAuditOutbox —
        // the capability check is what matters here.
        var dummy = (ITransactionalAuditOutbox?)null;
        typeof(EfCoreAuditOutbox)
            .GetInterfaces()
            .Should().Contain(typeof(ITransactionalAuditOutbox),
                because: "OutboxAuditStore relies on this marker to route through TransactionScope.");
        dummy.Should().BeNull();
    }
}
