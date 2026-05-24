# SensitiveFlow

<p align="center">
  <img src="https://raw.githubusercontent.com/MateusjsSilva/SensitiveFlow/main/assets/logo.png" alt="SensitiveFlow logo" width="200" />
</p>

[![CI](https://github.com/MateusjsSilva/SensitiveFlow/actions/workflows/ci.yml/badge.svg)](https://github.com/MateusjsSilva/SensitiveFlow/actions/workflows/ci.yml)
[![Container Tests](https://github.com/MateusjsSilva/SensitiveFlow/actions/workflows/container-tests.yml/badge.svg)](https://github.com/MateusjsSilva/SensitiveFlow/actions/workflows/container-tests.yml)
[![CodeQL](https://github.com/MateusjsSilva/SensitiveFlow/actions/workflows/codeql.yml/badge.svg)](https://github.com/MateusjsSilva/SensitiveFlow/actions/workflows/codeql.yml)
[![NuGet](https://img.shields.io/nuget/v/SensitiveFlow.Core?label=nuget)](https://www.nuget.org/packages/SensitiveFlow.Core)
[![NuGet Downloads](https://img.shields.io/nuget/dt/SensitiveFlow.Core)](https://www.nuget.org/packages?q=SensitiveFlow)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-8%20%7C%209%20%7C%2010-blue)](https://dotnet.microsoft.com)

**SensitiveFlow** is a .NET library that brings observability and control to sensitive data flows through automatic auditing, log redaction, JSON masking, and pseudonymization. Mark your data once, get automatic protection everywhere.

> **Important:** SensitiveFlow is a tool to help you manage sensitive data safely, not a guarantee of complete data protection by itself. You are responsible for how you use these primitives in your application and for ensuring they meet your requirements.

## Why SensitiveFlow?

Sensitive data flows through your application constantly: EF Core database saves, HTTP JSON responses, structured logs, error messages. Without SensitiveFlow, that data is exposed everywhere—in logs, in responses, in backups, in error traces—often with no visibility into where it leaked or why.

SensitiveFlow gives you:

- **Automatic audit trail** — Every database change to a sensitive field is logged with who changed it, when, what changed, and why (from your request context). No manual instrumentation.
- **Log redaction** — Your structured logger scrubs sensitive values *before* they reach any sink. A developer who accidentally logs a customer's email will never see it in the logs; it's redacted automatically.
- **JSON response masking** — ASP.NET Core responses automatically mask sensitive fields in your JSON output without changing your serialization code.
- **Reversible pseudonymization** — Replace real values with tokens while keeping them queryable. Trade a customer's email for `token_abc123` in logs and analytics, then recover the original when needed.
- **Data retention & erasure** — Declare retention policies on fields; SensitiveFlow will anonymize or delete expired records on schedule.
- **Data subject export** — Generate privacy reports showing all data associated with a customer in your system.
- **Health checks** — Monitor whether your audit infrastructure is working; if your audit database fails, you'll know immediately instead of silently losing records.

## Packages

| Package | Description | Status |
|---------|-------------|--------|
| `SensitiveFlow.Core` | Attributes, enums, interfaces, models, exceptions | Preview |
| `SensitiveFlow.Audit` | Immutable audit trail -- bring your own durable store; retry and buffered decorators included | Preview |
| `SensitiveFlow.Audit.EFCore` | Durable EF Core-backed audit store (`IAuditStore` + `IBatchAuditStore`) | Preview |
| `SensitiveFlow.Audit.Snapshots.EFCore` | Durable EF Core-backed aggregate snapshot store (`IAuditSnapshotStore`) | Preview |
| `SensitiveFlow.TokenStore.EFCore` | Durable EF Core-backed token store for reversible pseudonymization (SQL Server/Postgres/SQLite) | Preview |
| `SensitiveFlow.TokenStore.Redis` | Distributed Redis-backed token store for multi-instance deployments | Preview |
| `SensitiveFlow.EFCore` | SaveChanges interceptor for automatic auditing | Preview |
| `SensitiveFlow.AspNetCore` | Middleware for actor/IP context enrichment | Preview |
| `SensitiveFlow.Logging` | ILogger decorator for PII redaction in logs | Preview |
| `SensitiveFlow.Diagnostics` | OpenTelemetry bridge (ActivitySource + Meter) for audit/logging spans & metrics | Preview |
| `SensitiveFlow.HealthChecks` | Microsoft health checks for audit/token infrastructure | Preview |
| `SensitiveFlow.Anonymization` | Masking, anonymization, pseudonymization, erasure, data export, and deterministic fingerprints | Preview |
| `SensitiveFlow.Json` | `System.Text.Json` modifier that masks/redacts/omits annotated properties at serialization time | Preview |
| `SensitiveFlow.Retention` | Retention metadata and expiration hook contracts | Preview |
| `SensitiveFlow.Analyzers` | Roslyn analyzers for privacy anti-patterns | Preview |
| `SensitiveFlow.Analyzers.CodeFixes` | Quick-fix providers for SF0001/SF0002 (wrap with `.MaskEmail()` / `.MaskPhone()` / `.MaskName()`) | Preview |
| `SensitiveFlow.SourceGenerators` | Source generator that precomputes sensitive/retention member metadata | Preview |
| `SensitiveFlow.TestKit` | xUnit conformance bases for `IAuditStore` / `ITokenStore` plus a `SensitiveDataAssert` leak-detection helper | Preview |
| `SensitiveFlow.Tool` | `dotnet tool` command for discovery reports from annotated assemblies | Preview |

## Quick Start

### 1. Install and annotate

```bash
dotnet add package SensitiveFlow.AspNetCore.EFCore
dotnet add package Microsoft.EntityFrameworkCore.SqlServer # or your EF Core provider
```

Then mark your sensitive fields:

```csharp
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Enums;

public class Customer
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;

    [PersonalData(Category = DataCategory.Identification)]
    public string Name { get; set; } = string.Empty;

    [PersonalData(Category = DataCategory.Contact)]
    public string Email { get; set; } = string.Empty;

    [SensitiveData(Category = SensitiveDataCategory.Financial)]
    [RetentionData(Years = 5, Policy = RetentionPolicy.AnonymizeOnExpiration)]
    public string TaxId { get; set; } = string.Empty;
}
```

### 2. Register and start

```csharp
using SensitiveFlow.AspNetCore.EFCore.Extensions;
using SensitiveFlow.Core.Profiles;
using SensitiveFlow.EFCore.Interceptors;

// Register SensitiveFlow
builder.Services.AddSensitiveFlowWeb(options =>
{
    options.UseProfile(SensitiveFlowProfile.Balanced);
    options.UseEfCoreStores(
        audit => audit.UseSqlServer("Server=.;Database=Audit;..."),
        tokens => tokens.UseSqlServer("Server=.;Database=Tokens;..."));
    
    options.EnableEfCoreAudit();
    options.EnableAspNetCoreContext();
    options.EnableJsonRedaction();
    options.EnableLoggingRedaction();
    options.EnableValidation();
    options.EnableHealthChecks();
});

// Wire the interceptor and middleware
builder.Services.AddDbContext<AppDbContext>((sp, opt) =>
    opt.UseSqlServer(connectionString)
        .AddInterceptors(sp.GetRequiredService<SensitiveDataAuditInterceptor>()));

var app = builder.Build();
app.UseSensitiveFlow();
app.MapHealthChecks("/health");
```

### 3. See the magic

Every time your code saves a customer, SensitiveFlow automatically:

- **Creates an audit record** showing who changed what field, when, and from what to what
- **Scrubs logs** — if a developer logs `email: {customer.Email}`, the actual email never appears in logs
- **Masks JSON responses** — API endpoints return `"email": "[REDACTED]"` instead of the real address
- **Tracks IP addresses** without storing them raw — instead stores a pseudonymized token
- **Validates retention policies** — knows when data should expire or be anonymized

No additional code needed. SensitiveFlow works at the infrastructure level.

### 4. Verify it works

Check the `/health` endpoint to ensure your audit and token infrastructure are connected:

```bash
curl http://localhost:5000/health
```

Success means your audit database is reachable and healthy.

### Schema setup

SensitiveFlow does not create tables automatically. Before your first write, create:

- Your application tables (via EF Core migrations)
- SensitiveFlow audit/token tables (via [SQL scripts](tools/migrations/) or EF Core)

See [Database Providers](docs/database-providers.md) for per-provider setup and schema details. The samples create schema automatically on startup for convenience; production apps should use migrations or deployment scripts.

## What You Get

| Feature | Example | Why |
|---------|---------|-----|
| **Audit trail** | `AuditRecord: salary changed from $50k → $60k by manager@company.com at 2025-06-15T10:30:00Z` | Know who changed sensitive data and when; essential for investigation and accountability |
| **Transactional EF Core audit** | `SaveChangesAsync()` drives sensitive-field audit capture from EF Core change tracking | Capture sensitive mutations at the data layer instead of relying on every handler to remember audit code |
| **Durable audit outbox** | Audit records can be queued for reliable downstream delivery to SIEM, data lakes, or audit dashboards | Keep audit delivery resilient when external systems are temporarily unavailable |
| **Tamper-evident chain** | SHA-256 linked audit records carry previous/current hashes | Detect missing, reordered, or altered audit records during verification |
| **Log redaction** | `logger.LogInformation("Processing user: {Email}", email)` → logs show `Email: [REDACTED]` | Prevent accidental leaks in logs, error messages, monitoring systems, or backups |
| **JSON masking** | `GET /api/employee/123` → `{"name":"John","salary":"[REDACTED]","ssn":"[REDACTED]"}` | API responses never expose sensitive fields even if you forget to scrub them in code |
| **IP pseudonymization** | IP `203.0.113.42` → token `ip_token_xyz` in audit logs; recoverable via token store | Audit shows request origin without storing raw IPs in plaintext |
| **Distributed token store** | Redis-backed token mappings work across multiple app instances | Keep pseudonymization consistent in horizontally scaled services |
| **Audit infrastructure health** | Health checks cover audit store, token store, and durable outbox | Catch broken privacy infrastructure before silent audit loss |
| **Diagnostics and metrics** | OpenTelemetry-friendly spans and meters for audit/redaction paths | Observe latency, failures, and behavior inside the privacy pipeline |
| **Retention policies** | `[RetentionData(Years=7, AnonymizeOnExpiration)]` → field automatically anonymized after 7 years | Control how long sensitive data stays in your systems; delete when no longer needed |
| **Data export** | Single API call to collect all data associated with a user | Generate comprehensive reports for users; useful for transparency and debugging |
| **Data erasure** | Schedule erasure or call API to fully remove user's data from all tables | Clean removal of user data when requested; useful for testing and cleanup |

## Going Deeper

Once the basics work, explore:

- **[Durable Outbox](docs/audit.md#audit-outbox)** — guaranteed audit delivery even if database is temporarily unavailable
- **[Retry, Backoff & Dead Letters](docs/audit.md#retrying-transient-failures)** — automatic exponential backoff with jitter for transient audit failures, plus outbox dead-letter handling for exhausted delivery attempts
- **[Transactional EF Core Audit](docs/efcore.md)** — audit sensitive EF Core changes from `SaveChangesAsync` with request actor/IP context attached
- **[Tamper-Evident Audit Chain](docs/audit.md#tamper-evident-hash-chain)** — SHA-256 linked records for integrity verification
- **[Health Checks](docs/policies-discovery-health.md)** — monitor audit stores, token stores, and outbox infrastructure
- **[Internal Diagnostics](docs/diagnostics.md)** — OpenTelemetry-friendly spans, metrics, and package diagnostics for the SensitiveFlow pipeline
- **[Profiles](docs/policies.md)** — switch from `Balanced` to `Strict` (redact everything) or `Permissive` (trust some fields)
- **[Custom policies](docs/policies.md)** — define your own classification rules
- **[OpenTelemetry](docs/diagnostics.md)** — wire SensitiveFlow ActivitySource/Meter into your existing tracing and metrics backend
- **[Redis distributed token store](docs/backends-example.md#redis---token-store-distributed)** — share reversible pseudonymization tokens across app instances
- **[Caching token store](docs/anonymization.md#caching)** — speed up pseudonymization lookups with in-memory cache
- **[Data subject reports](docs/anonymization.md#export)** — customize what fields appear in privacy reports

See the [full documentation](docs/README.md) for all features.

## Samples

The repository includes runnable examples. After cloning:

```bash
cd samples/QuickStart.Sample
dotnet run

cd ../WebApi.Sample
dotnet run

# Distributed token store with Redis
cd ../Redis.Microservice.Sample
dotnet run
```

**Sample Overview:**
| Sample | Focus | Use Case |
|--------|-------|----------|
| **QuickStart.Sample** | Minimal setup | Learning basics |
| **WebApi.Sample** | Full features | Production reference |
| **MinimalApi.Sample** | Minimal APIs | Modern ASP.NET Core routing |
| **Redis.Sample** | Console app | Standalone token generation |
| **Redis.Microservice.Sample** | Multi-instance API | Horizontal scaling, distributed token store with health checks and Swagger |

**Running Redis sample:**
```bash
# Terminal 1: Start Redis
docker run -d -p 6379:6379 redis:7.0

# Terminal 2: Run first instance (port 5001)
cd samples/Redis.Microservice.Sample
dotnet run

# Terminal 3: Test with curl
curl -X POST https://localhost:5001/api/pseudonymization/anonymize \
  -H "Content-Type: application/json" \
  -d '{"value": "alice@example.com"}' -k

# Check Swagger UI: https://localhost:5001/swagger
```

See [Redis.Microservice.Sample README](samples/Redis.Microservice.Sample/README.md) for multi-instance testing.

## Advanced: Package-by-package setup

The composition layer (`SensitiveFlow.AspNetCore.EFCore`) is recommended for ASP.NET Core + EF Core apps: install one package and call `AddSensitiveFlowWeb(...)`.

For teams needing fine-grained control over which packages to install, use the builder entry point from `SensitiveFlow.Audit`:

```csharp
builder.Services.AddSensitiveFlow(sf =>
{
    sf.UseEfCoreAuditStore<AppDbContext>()
      .UseJsonRedaction()
      .UseLoggingRedaction()
      .UseAspNetCore()
      .UseStartupValidation();
});
```

These paths are complementary. `AddSensitiveFlowWeb(...)` now delegates shared setup to the same builder internally, while the builder remains the per-package power-user path.

See [Package Reference](docs/package-reference.md) for the full setup matrix and manual registration calls for each service.

> **Do not use in-memory stores in production.** Audit records and token mappings must survive process restarts.

## Performance

All 7 packages have been benchmarked across 67 tests showing **< 5% overhead** on typical API requests. See [Performance Benchmarks](BENCHMARK_SUMMARY.md) for detailed results including:
- Retention policy evaluation: **27 nanoseconds**
- Redis token store: **2-5ms per operation**
- JSON masking: **<1ms per object**
- Logging redaction: **<1ms per message**
- Audit write: **<0.5ms** (in-memory) to **2-4ms** (database)

## Documentation

**Getting Started:**
- [Documentation index](docs/README.md)
- [Getting Started](docs/getting-started.md)
- [Quick Start (30 minutes)](docs/getting-started.md#quick-start)
- [Performance Benchmarks](BENCHMARK_SUMMARY.md) — 67 benchmarks, <5% overhead, production-ready

**Feature Guides:**
- [Package reference](docs/package-reference.md)
- [Audit trail](docs/audit.md)
- [EF Core integration](docs/efcore.md)
- [ASP.NET Core context](docs/aspnetcore.md)
- [JSON redaction](docs/json.md)
- [Anonymization & pseudonymization](docs/anonymization.md)
- [Retention & erasure](docs/retention.md)

**Distributed Systems:**
- [Redis Token Store](docs/backends-example.md#redis--token-store-distributed) — `SensitiveFlow.TokenStore.Redis` for multi-instance pseudonymization
- [Alternative backends](docs/backends-example.md)
- [Performance benchmarks](BENCHMARK_SUMMARY.md#package-by-package-results) — Redis store performance analysis

**Troubleshooting & Best Practices:**
- [Troubleshooting guide](docs/troubleshooting.md) — Diagnose common issues
- [Common pitfalls](docs/common-pitfalls.md) — 12 mistakes to avoid
- [AI skill guide](docs/ai-skill-sensitiveflow.md)

**Advanced Topics:**
- [Data subject export](docs/anonymization.md#export)
- [OpenTelemetry diagnostics](docs/diagnostics.md)
- [Custom audit policies](docs/policies.md)

## Design Principles

- **Observable behavior over aspirational goals** -- instruments what actually happens with sensitive data, not what should happen in theory.
- **Explicit metadata over implicit heuristics** -- every classification is opt-in via attributes.
- **Composition over lock-in** -- each module is optional and independently testable.
- **Safe defaults** -- the IP address is never stored raw; the log redactor strips sensitive values before they reach any sink.
- **Bring your own persistence** -- `IAuditStore` and `ITokenStore` are contracts, not implementations. You choose the database.

## License

MIT
