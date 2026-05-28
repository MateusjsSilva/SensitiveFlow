using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SensitiveFlow.AspNetCore.EFCore.Extensions;
using SensitiveFlow.Audit.EFCore;
using SensitiveFlow.TokenStore.EFCore;
using VerticalSlice.Sample.Infrastructure.Endpoints;
using VerticalSlice.Sample.Infrastructure.Mediator;
using VerticalSlice.Sample.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// ─── Persistence ───────────────────────────────────────────────────────────────
// The app DbContext gets the SensitiveFlow EF Core interceptor wired below via
// AddSensitiveFlowWeb + EnableEfCoreAudit. We attach it on the DbContext options
// so writes annotated with [PersonalData]/[SensitiveData] produce audit records.
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options
        .UseSqlite(builder.Configuration.GetConnectionString("App"))
        .AddInterceptors(sp.GetRequiredService<SensitiveFlow.EFCore.Interceptors.SensitiveDataAuditInterceptor>()));

// ─── SensitiveFlow ─────────────────────────────────────────────────────────────
// Single configuration call. Profile is bound from appsettings.json
// ("SensitiveFlow:Profile") — see the IConfiguration overload — then the fluent
// callback layers on the remaining infrastructure choices.
builder.Services.AddSensitiveFlowWeb(builder.Configuration.GetSection("SensitiveFlow"), options =>
{
    options.UseEfCoreStores(
        audit  => audit.UseSqlite(builder.Configuration.GetConnectionString("Audit")),
        tokens => tokens.UseSqlite(builder.Configuration.GetConnectionString("Tokens")));

    options.EnableJsonRedaction();
    options.EnableLoggingRedaction();
    options.EnableEfCoreAudit();
    options.EnableAspNetCoreContext();
    options.EnableDataSubjectErasure();
    options.EnableValidation();
    options.EnableHealthChecks();
});

// ─── Vertical-slice infrastructure ────────────────────────────────────────────
// Both calls scan the current assembly. Adding a new feature folder requires
// zero changes here — the handler and endpoint are auto-discovered.
var assembly = Assembly.GetExecutingAssembly();
builder.Services.AddFeatureMediator(assembly);
builder.Services.AddFeatureEndpoints(assembly);

var app = builder.Build();

await InitializeDatabasesAsync(app.Services);

app.UseSensitiveFlow();
app.MapHealthChecks("/health");
app.MapFeatureEndpoints();

app.MapGet("/", () => Results.Content(
    """
    SensitiveFlow Vertical-Slice Sample

    Try:
      POST /customers       — create one (returns dataSubjectId)
      GET  /customers       — list (annotated fields redacted in JSON)
      GET  /customers/{id}  — read by dataSubjectId
      DELETE /customers/{id} — GDPR erasure (overwrites PII in place)
      GET  /health          — health checks
    """, "text/plain"));

app.Run();

static async Task InitializeDatabasesAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();

    // For samples we recreate every DB on start. Production apps should use migrations.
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
