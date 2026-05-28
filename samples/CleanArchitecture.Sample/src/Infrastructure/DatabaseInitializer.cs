using CleanArchitecture.Sample.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SensitiveFlow.Audit.EFCore;
using SensitiveFlow.TokenStore.EFCore;

namespace CleanArchitecture.Sample.Infrastructure;

public static class DatabaseInitializer
{
    /// <summary>
    /// Recreates all SQLite databases for the sample. Production apps would use
    /// EF Core migrations and skip this entirely.
    /// </summary>
    public static async Task InitializeSampleDatabasesAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var appDb = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await appDb.Database.EnsureDeletedAsync();
        await appDb.Database.EnsureCreatedAsync();

        await using var auditDb = await scope.ServiceProvider
            .GetRequiredService<IDbContextFactory<AuditDbContext>>().CreateDbContextAsync();
        await auditDb.Database.EnsureDeletedAsync();
        await auditDb.Database.EnsureCreatedAsync();

        await using var tokenDb = await scope.ServiceProvider
            .GetRequiredService<IDbContextFactory<TokenDbContext>>().CreateDbContextAsync();
        await tokenDb.Database.EnsureDeletedAsync();
        await tokenDb.Database.EnsureCreatedAsync();
    }
}
