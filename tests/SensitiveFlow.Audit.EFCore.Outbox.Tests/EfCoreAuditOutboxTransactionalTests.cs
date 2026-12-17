using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SensitiveFlow.Audit.EFCore.Extensions;
using SensitiveFlow.Audit.EFCore.Outbox.Extensions;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Models;

namespace SensitiveFlow.Audit.EFCore.Outbox.Tests;

public sealed class EfCoreAuditOutboxTransactionalTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Append_WithFileBackedSqlite_PersistsBothOrRollsBack(bool batch)
    {
        var path = Path.GetTempFileName();
        try
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false,
                DefaultTimeout = 2
            }.ToString();
            var services = new ServiceCollection();
            services.AddEfCoreAuditStore(options => options.UseSqlite(connectionString));
            services.AddEfCoreAuditOutbox();
            await using var provider = services.BuildServiceProvider();
            var factory = provider.GetRequiredService<IDbContextFactory<AuditDbContext>>();
            await using var database = await factory.CreateDbContextAsync();
            await database.Database.EnsureCreatedAsync();
            var store = Assert.IsAssignableFrom<IBatchAuditStore>(provider.GetRequiredService<IAuditStore>());
            var outbox = provider.GetRequiredService<IDurableAuditOutbox>();

            AuditRecord NewRecord() => new()
            {
                DataSubjectId = "customer",
                Entity = "Customer",
                Field = "Email",
                Operation = AuditOperation.Create
            };

            Task AppendAsync() => batch
                ? store.AppendRangeAsync([NewRecord(), NewRecord()])
                : store.AppendAsync(NewRecord());

            await AppendAsync();
            var expected = batch ? 2 : 1;
            Assert.Equal(expected, await database.AuditRecords.CountAsync());
            Assert.Equal(expected, (await outbox.DequeueBatchAsync(10)).Count);

            await database.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER RejectOutbox BEFORE INSERT ON AuditOutboxEntries
                BEGIN
                    SELECT RAISE(ABORT, 'test outbox failure');
                END;
                """);
            await Assert.ThrowsAsync<DbUpdateException>(AppendAsync);
            Assert.Equal(expected, await database.AuditRecords.CountAsync());
            Assert.Equal(expected, (await outbox.DequeueBatchAsync(10)).Count);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
