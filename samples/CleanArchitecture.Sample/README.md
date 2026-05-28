# SensitiveFlow + Clean Architecture sample

Shows how to plug SensitiveFlow into a layered Clean-Architecture app without
leaking infra concerns into Domain or Application.

## Layers

| Layer | References | What it contains |
|---|---|---|
| **Domain** | `SensitiveFlow.Core` (attributes only) | Entities + `[PersonalData]`/`[SensitiveData]` declarations |
| **Application** | Domain | Use cases + ports (`ICustomerRepository`, `IErasureService`) |
| **Infrastructure** | Application + `SensitiveFlow.AspNetCore.EFCore` + `SensitiveFlow.Anonymization` | EF Core repository, `IErasureService` adapter, `AddInfrastructure` composition root |
| **Api** | Application + Infrastructure | Minimal API endpoints. **No SensitiveFlow reference** |

The dependency rule is enforced by project references — the Api csproj has no
`SensitiveFlow.*` reference at all, so it physically cannot accidentally take
one.

## Where SensitiveFlow plugs in

Only [`Infrastructure/DependencyInjection.cs`](src/Infrastructure/DependencyInjection.cs):

```csharp
public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
{
    services.AddDbContext<AppDbContext>((sp, options) =>
        options
            .UseSqlite(configuration.GetConnectionString("App"))
            .AddInterceptors(sp.GetRequiredService<SensitiveDataAuditInterceptor>()));

    services.AddScoped<ICustomerRepository, CustomerRepository>();
    services.AddScoped<IErasureService, ErasureServiceAdapter>();

    services.AddSensitiveFlowWeb(configuration.GetSection("SensitiveFlow"), options =>
    {
        options.UseEfCoreStores(...);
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
```

## Running

```
dotnet run --project samples/CleanArchitecture.Sample/src/Api
```

Visit <http://localhost:5000/>.
