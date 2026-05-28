# Getting Started with SensitiveFlow

SensitiveFlow is a .NET library that brings observability and control to sensitive data at runtime. It audits EF Core changes, redacts sensitive JSON/log output, and provides masking, pseudonymization, retention, export, and erasure utilities.

## Quick Start (recommended)

Install the single composition package:

```bash
dotnet add package SensitiveFlow.AspNetCore.EFCore
dotnet add package Microsoft.EntityFrameworkCore.SqlServer # or your EF Core provider
```

This brings in the full recommended ASP.NET Core + EF Core stack. The database
provider package remains app-owned, so the same SensitiveFlow setup works with any
EF Core provider.

The runnable samples in this repository target .NET 10. Use the .NET 10 SDK when
running `samples/QuickStart.Sample`, `samples/MinimalApi.Sample`, or
`samples/WebApi.Sample`.

### One-line setup (fastest path)

If you just want safe defaults, the single call below wires the whole stack —
audit, JSON redaction, log redaction, EF Core interception, ASP.NET Core context,
data-subject export/erasure, validation, and health checks:

```csharp
builder.Services.AddSensitiveFlowQuickstart(
    audit  => audit.UseSqlServer(builder.Configuration.GetConnectionString("Audit")),
    tokens => tokens.UseSqlServer(builder.Configuration.GetConnectionString("Tokens")));
```

The two callbacks let you pick any EF Core provider (SqlServer, Sqlite, PostgreSQL,
MySql, etc.) — `AddSensitiveFlowQuickstart` does not assume one. The third optional
argument is the security profile, defaulting to `Balanced`.

Apps that need to enable/disable individual features keep using
`AddSensitiveFlowWeb(options => ...)` — see Step 2 below.

### Step 1 - Annotate your entities and DTOs

Annotate your domain entities:

```csharp
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;

public class Customer
{
    public Guid Id { get; set; }
    public string DataSubjectId { get; set; } = string.Empty;

    [PersonalData(Category = DataCategory.Identification)]
    public string Name { get; set; } = string.Empty;

    [PersonalData(Category = DataCategory.Contact)]
    public string Email { get; set; } = string.Empty;

    [SensitiveData(Category = SensitiveDataCategory.Financial)]
    [RetentionData(Years = 5, Policy = RetentionPolicy.AnonymizeOnExpiration)]
    public string TaxId { get; set; } = string.Empty;
}
```

`DataSubjectId` or `UserId` is required for EF Core audit correlation.

When you return DTOs from endpoints, **annotate the corresponding properties** to ensure JSON redaction applies. See [DTO Pattern](dto-pattern.md) for detailed guidance.

### Step 2 - Register SensitiveFlow

```csharp
using SensitiveFlow.AspNetCore.EFCore.Extensions;
using SensitiveFlow.Core.Profiles;
using SensitiveFlow.EFCore.Interceptors;

builder.Services.AddSensitiveFlowWeb(options =>
{
    options.UseProfile(SensitiveFlowProfile.Balanced);

    options.UseEfCoreStores(
        audit => audit.UseSqlServer(builder.Configuration.GetConnectionString("Audit")),
        tokens => tokens.UseSqlServer(builder.Configuration.GetConnectionString("Tokens")));

    options.EnableEfCoreAudit();
    options.EnableAspNetCoreContext();
    options.EnableLoggingRedaction();
    options.EnableJsonRedaction();
    options.EnableValidation();
    options.EnableHealthChecks();

    // Enable as needed:
    // options.EnableOutbox();
    // options.EnableDiagnostics();
    // options.EnableAuditStoreRetry();
    // options.EnableCachingTokenStore();
    // options.EnableRetention().EnableRetentionExecutor();
    // options.EnableDataSubjectExport().EnableDataSubjectErasure();
});
```

### IDE autocomplete for appsettings.json

A JSON schema is published at
`https://raw.githubusercontent.com/MateusjsSilva/SensitiveFlow/main/assets/sensitiveflow.appsettings.schema.json`.
Reference it from your `appsettings.json` to get IntelliSense + validation in VS Code,
Rider, and Visual Studio when editing the `"SensitiveFlow"` section:

```json
{
  "$schema": "https://raw.githubusercontent.com/MateusjsSilva/SensitiveFlow/main/assets/sensitiveflow.appsettings.schema.json",
  "SensitiveFlow": {
    "Profile": "Balanced"
  }
}
```

### Step 2b - (Optional) Bind the profile from appsettings.json

Both `AddSensitiveFlow` and `AddSensitiveFlowWeb` accept an `IConfiguration`
section. The fluent callback runs **after** the bind, so programmatic settings
override anything from configuration.

```json
// appsettings.json
{
  "SensitiveFlow": {
    "Profile": "Strict"
  }
}
```

```csharp
builder.Services.AddSensitiveFlowWeb(
    builder.Configuration.GetSection("SensitiveFlow"),
    options =>
    {
        options.UseEfCoreStores(audit, tokens);
        options.EnableEfCoreAudit();
        // ...
    });
```

The same overload exists on the granular extensions:
`AddSensitiveFlowLogging(IConfiguration)`, `AddSensitiveFlowJsonRedaction(IConfiguration)`,
`AddSensitiveFlowValidation(IConfiguration)`. Unknown profile values keep the
default — startup does not throw on a bad config string.

### Step 3 - Wire your DbContext and middleware

```csharp
builder.Services.AddDbContext<AppDbContext>((provider, options) =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("App"));
    options.AddInterceptors(provider.GetRequiredService<SensitiveDataAuditInterceptor>());
});

var app = builder.Build();

// Place before UseAuthentication.
app.UseSensitiveFlow();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health");
```

### What you get

| Feature | How it works |
|---------|-------------|
| EF Core audit | Every `SaveChangesAsync` on `[PersonalData]`/`[SensitiveData]` fields writes `AuditRecord` |
| HTTP context | Middleware fills `ActorId`/`IpAddressToken` (pseudonymized) |
| JSON redaction | `System.Text.Json` output is masked/redacted automatically |
| Log redaction | `[Sensitive]` markers and annotated members are scrubbed |
| Startup validation | Verifies configured infrastructure at startup |
| Health checks | `/health` endpoint monitors audit and token stores |

### Adopting SensitiveFlow in an existing app

The library is designed to drop into apps that already have a DI graph. The
rules to know:

- **`TryAdd` everywhere it matters.** SensitiveFlow does not overwrite
  registrations the host already owns (`IPseudonymizer`, `IConnectionMultiplexer`,
  options POCOs). If your app registered an `HmacPseudonymizer` before
  composing SensitiveFlow, your registration stays.
- **Conflict warnings.** When a host-owned registration is detected,
  `AddSensitiveFlowWeb` records a conflict (`SF-DI-001`, `SF-DI-002`, or
  `SF-DI-003`) that surfaces as an `ILogger` warning when the app starts.
- **`AddSensitiveFlow` is idempotent.** Modular apps can call it from each
  module; the options singleton is reused across calls.
- **Fail-fast on incoherent wiring.** For example, `AddEfCoreAuditOutbox` now
  throws if no audit store is registered — silent no-op was a foot-gun.

For architectural examples, see [Vertical Slice sample](../samples/VerticalSlice.Sample/README.md)
and [Clean Architecture sample](../samples/CleanArchitecture.Sample/README.md).

### Next steps

- [Package reference](package-reference.md): full package-by-package reference and the `SensitiveFlow.AspNetCore.EFCore` composition layer.
- [Audit](audit.md): retry, buffering, outbox, snapshots, and query concepts.
- [EF Core](efcore.md): interceptor behavior and entity requirements.
- [ASP.NET Core](aspnetcore.md): request context and IP pseudonymization.
- [JSON redaction](json.md): `System.Text.Json` output protection.
- [Anonymization](anonymization.md): token stores, masking, export, erasure, fingerprints.
- [Retention](retention.md): scheduled retention evaluation and execution.

## Advanced: per-package setup

If you need precise control over which packages are installed and how each service
is registered, see the [Package Reference](package-reference.md) for a full
package-by-package setup matrix with individual registration calls.

The composition package is the recommended path for new adopters. The granular
extension methods (e.g. `AddEfCoreAuditStore`, `AddSensitiveFlowEFCore`) continue
to work and are documented in the package reference for teams that need them.

### Choosing an entry point

SensitiveFlow has two primary registration entry points:

| Entry point | Package | Use when |
| --- | --- | --- |
| `AddSensitiveFlowWeb(options => ...)` | `SensitiveFlow.AspNetCore.EFCore` | You are building an ASP.NET Core + EF Core app and want one package plus one method to wire the recommended stack. |
| `AddSensitiveFlow(sf => ...)` | `SensitiveFlow.Audit` plus whichever feature packages you reference | You want per-package control while still keeping the setup in one fluent block. |

They are complementary. `AddSensitiveFlowWeb` is the newcomer-friendly web
composition path; internally it now uses the same `SensitiveFlowBuilder` entry
point so shared wiring, policies, JSON/logging redaction, and audit-store setup
stay aligned with the granular builder.

### Lightweight builder (per-package, fluent)

For applications that don't want the full `SensitiveFlow.AspNetCore.EFCore`
composition layer but still prefer a single registration call, the
`SensitiveFlow.Audit` package ships a fluent builder. Each package contributes
its own `Use*` extension methods that show up in IntelliSense only when that
package is referenced:

```csharp
using SensitiveFlow.Audit.Extensions;

builder.Services.AddSensitiveFlow(sf =>
{
    sf.UseEfCoreAuditStore<AppDbContext>()
      .UseHashChaining()
      .UseHmacPseudonymizer(builder.Configuration["Audit:Secret"]!)
      .UseJsonRedaction()
      .UseLoggingRedaction()
      .UseAspNetCore()
      .UseStartupValidation();
});
```

Use this when you want each package's setup in one place but don't want the
heavier `SensitiveFlow.AspNetCore.EFCore` composition layer. See
[audit.md](audit.md#unified-registration-recommended) for the full builder surface.

## Database schema

SensitiveFlow does not create tables automatically. The app tables and the
SensitiveFlow audit/token/outbox tables must exist before the first write.

Three options, in order of preference:

1. **EF Core migrations** owned by your app — best for teams already using EF Core.
2. **Idempotent SQL scripts** shipped in [`tools/migrations/`](../tools/migrations/) — one folder per supported provider (`sqlite`, `sqlserver`, `postgres`). See [Database providers](database-providers.md) for the full matrix and provider-specific notes.
3. **`EnsureCreatedAsync()`** — fine for samples and tests, **not for production**: it skips migrations entirely.

If the schema is missing at runtime, SensitiveFlow now throws
`SensitiveFlowSchemaNotInitializedException` (code `SF-SCHEMA-001`) instead of
leaking a raw provider error. The message points you back to the migration scripts.

The audit outbox dispatcher is also defensive: if polling fails because the
durable outbox table is absent or the database is unavailable, it logs the
infrastructure failure and suspends polling by default instead of stopping the
application host. Apply the schema and restart the app.

The repository samples (`QuickStart`, `MinimalApi`, `WebApi`) call
`EnsureCreatedAsync()` on startup so you can try them immediately. **Do not copy
that pattern into production apps** — use migrations or the scripts in
`tools/migrations/`.
