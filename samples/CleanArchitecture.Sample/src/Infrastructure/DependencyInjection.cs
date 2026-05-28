using CleanArchitecture.Sample.Application.Abstractions;
using CleanArchitecture.Sample.Infrastructure.Anonymization;
using CleanArchitecture.Sample.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SensitiveFlow.AspNetCore.EFCore.Extensions;
using SensitiveFlow.EFCore.Interceptors;

namespace CleanArchitecture.Sample.Infrastructure;

/// <summary>
/// Single Infrastructure composition entry. The API project calls this once
/// and never touches SensitiveFlow APIs directly — the abstraction boundary
/// is enforced at the project-reference level (Api has no reference to
/// SensitiveFlow.* packages).
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // App DbContext with the SensitiveFlow EF Core interceptor attached.
        // The interceptor reads [PersonalData]/[SensitiveData] attributes from the Domain
        // entity at SaveChanges time and emits audit records — no infra calls in Domain.
        services.AddDbContext<AppDbContext>((sp, options) =>
            options
                .UseSqlite(configuration.GetConnectionString("App"))
                .AddInterceptors(sp.GetRequiredService<SensitiveDataAuditInterceptor>()));

        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IErasureService, ErasureServiceAdapter>();

        // SensitiveFlow composition. Profile from appsettings → "SensitiveFlow:Profile".
        services.AddSensitiveFlowWeb(configuration.GetSection("SensitiveFlow"), options =>
        {
            options.UseEfCoreStores(
                audit  => audit.UseSqlite(configuration.GetConnectionString("Audit")),
                tokens => tokens.UseSqlite(configuration.GetConnectionString("Tokens")));

            options.EnableJsonRedaction();
            options.EnableLoggingRedaction();
            options.EnableEfCoreAudit();
            options.EnableAspNetCoreContext();
            options.EnableDataSubjectErasure();
            options.EnableValidation();
            options.EnableHealthChecks();
        });

        return services;
    }
}
