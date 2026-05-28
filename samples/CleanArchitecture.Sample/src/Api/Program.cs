using CleanArchitecture.Sample.Api.Endpoints;
using CleanArchitecture.Sample.Application;
using CleanArchitecture.Sample.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Composition root. Each layer exposes one Add* call; the Api orchestrates them.
// Note: no SensitiveFlow.* using — the library is hidden behind Infrastructure.
builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

var app = builder.Build();

await DatabaseInitializer.InitializeSampleDatabasesAsync(app.Services);

app.UseInfrastructure();
app.MapHealthChecks("/health");
app.MapCustomerEndpoints();

app.MapGet("/", () => Results.Content(
    """
    SensitiveFlow Clean-Architecture Sample

    Layers (each in src/):
      Domain          POCO entities + SensitiveFlow attributes (no infra)
      Application     Use cases + Abstractions (ports). No SensitiveFlow.
      Infrastructure  EF Core, SensitiveFlow composition, repository adapters
      Api             Minimal API endpoints over use cases. No SensitiveFlow.

    Try:
      POST   /customers       — create
      GET    /customers       — list (redacted in JSON)
      GET    /customers/{id}  — read
      DELETE /customers/{id}  — GDPR erasure
      GET    /health
    """, "text/plain"));

app.Run();
