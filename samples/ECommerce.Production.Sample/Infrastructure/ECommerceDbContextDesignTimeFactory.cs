using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace ECommerce.Production.Sample.Infrastructure;

/// <summary>
/// Used by <c>dotnet ef</c> tooling (Add-Migration, Update-Database, etc.) to construct an
/// <see cref="ECommerceDbContext"/> without going through the full <c>WebApplication</c>
/// pipeline. This sidesteps the runtime DI graph (audit interceptor, request scope, etc.)
/// that the design-time host cannot materialize.
/// </summary>
internal sealed class ECommerceDbContextDesignTimeFactory : IDesignTimeDbContextFactory<ECommerceDbContext>
{
    public ECommerceDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        var options = new DbContextOptionsBuilder<ECommerceDbContext>()
            .UseSqlServer(configuration.GetConnectionString("DefaultConnection"))
            .Options;
        return new ECommerceDbContext(options);
    }
}
