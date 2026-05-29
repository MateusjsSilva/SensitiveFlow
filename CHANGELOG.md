# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Follow-up hardening

A second audit pass closes the items that were deferred in the first preview.5 hardening pass.

#### Atomic outbox writes

- **New `ITransactionalAuditOutbox` capability marker.** Implementations advertise that they
  can enlist the outbox write in an ambient `System.Transactions.Transaction`. The bundled
  `EfCoreAuditOutbox` now implements it — EF Core enlists each connection in the ambient
  transaction automatically when `CreateDbContextAsync` runs inside a `TransactionScope`.
- **`OutboxAuditStore` routes through `TransactionScope` when both sides are capable.**
  When the inner store implements `IAuditStoreTransaction` and the outbox implements
  `ITransactionalAuditOutbox`, the audit row + outbox row commit or roll back together. The
  best-effort path remains as the fallback for non-transactional pairs, documented in the
  class XML.
- **Coverage note:** the dedicated outbox test currently verifies the capability marker and
  routing contract rather than a full end-to-end rollback/commit integration scenario.

#### Library-wide ConfigureAwait

- **`CA2007` is enabled as `warning` in `src/.editorconfig`.** Library code should never
  capture the caller's `SynchronizationContext`. The decorators, stores, and interceptors —
  the deadlock-prone paths — already use `ConfigureAwait(false)`. `WarningsNotAsErrors`
  carries the rule for the remaining helper/utility files while the rest of the migration is
  rolled out.

#### Property-based tests for the cache

- **`CachingTokenStorePropertyTests` uses FsCheck** to exercise the LRU and concurrent
  paths with random inputs and ~180 generated iterations per property. Guards the
  invariants the previous `ConcurrentQueue`-based implementation kept silently breaking:
  concurrent callers see consistent tokens, repeated insertions preserve deterministic
  token mapping, and the eviction loop never throws under mixed read/write races.

#### Audit of supporting packages

- **`SensitiveFlow.TestKit.Threading.IAuditStore` renamed to `ITestRecordSink`** to remove
  the type-name collision with `SensitiveFlow.Core.Interfaces.IAuditStore`. Users importing
  both namespaces previously hit `CS0104`. `ThreadSafeAuditStore` now uses the renamed
  interface and `Clear()` calls `ConcurrentBag.Clear()` directly instead of draining via
  `TryTake`.
- **`InstrumentedAuditStore` tags traces with the exception type name** instead of
  `ex.Message`. The message can carry inner-store text (connection-string fragments,
  identifiers) and ends up in OpenTelemetry backends — the same leak class the Redis fix
  closed.
- **`TokenStoreHealthCheck` is now honest when active probing is unavailable.** If a token
  store does not implement `IHealthProbe`, the health check reports `Degraded` instead of
  silently returning `Healthy` without verifying connectivity or durability.
- **`WrapWithMaskCodeFixProvider` now uses its existing semantic and configuration helpers
  at runtime.** Custom patterns from `CodeFixConfiguration` are consulted first, semantic
  analysis can now suggest richer masking methods such as `MaskCreditCard`, and the legacy
  name-based heuristic remains as the fallback.

### Hardening

A package-by-package audit identified 20+ correctness/privacy issues. This rollup
fixes them or, where the change would be too broad, documents the boundary clearly.

#### Privacy (P0)

- **`RedisTokenStore` no longer leaks PII through exceptions.** The transaction-failure
  message used to be `"Failed to store token mapping in Redis. Token: {token}, Value: {value}"`,
  which would land in APM tools (Sentry, Application Insights). Both the value (PII) and
  token (the pseudonymization key) are now omitted. The `KeyNotFoundException` from
  `ResolveTokenAsync` likewise no longer echoes the token.

#### Reliability (P0/P1)

- **`OutboxAuditStore` delivery guarantees now match reality.** The XML docs and the
  internal `ExecuteAsync` flow explicitly describe what is and is not atomic: when the
  EF Core outbox opens its own DbContext the audit row and outbox row commit in
  independent transactions. If the outbox enqueue fails the audit row remains and the
  exception propagates to the caller, who can compensate. The previous docs implied
  full atomicity, which the implementation never delivered.
- **`BufferedAuditStore` retries flush failures with exponential backoff before
  faulting.** A single transient blip used to permanently kill the background worker.
  New options `FlushMaxAttempts` (default `5`), `FlushInitialRetryDelay` (default
  `250ms`), and `FlushMaxRetryDelay` (default `5s`) control the policy.
- **`CachingTokenStore` LRU eviction no longer races or leaks.** The previous
  `ConcurrentQueue` tracked every `Remember` call without dedup, so values inserted
  twice grew the queue unboundedly. The new implementation uses a guarded `LinkedList`
  plus an entry dictionary: O(1) move-to-back, O(1) eviction, no double-tracking, no
  race in the eviction loop.
- **`SensitiveDataAuditInterceptor` no longer calls the deprecated sync
  `IPseudonymizer.Pseudonymize`.** The audit capture path is now async end-to-end so
  ASP.NET Core hosts can't hit a sync-over-async deadlock under high concurrency. The
  sync `SavingChanges`/`SavedChanges` overrides still detach via `Task.Run` for the
  console/background-service use case, with prominent warnings in their XML docs.
- **`SensitiveDataAuditInterceptor` skips redundant `DetectChanges()`.** When
  `AutoDetectChangesEnabled` is true (the default), EF Core already runs `DetectChanges`
  immediately before the interceptor fires; we now only call it ourselves when the host
  has disabled auto-detection.

#### Retention rewrite (P1/P2/P3)

- **`RetentionSchedulerHostedService` no longer OOMs on large tables.** The previous
  implementation called `ToListAsync` over each DbSet via reflection. The new
  implementation paginates with `Skip`/`Take` (page size configurable via
  `RetentionSchedulerOptions.PageSize`, default `1000`) and persists changes between
  pages so memory stays bounded.
- **Reflection is cached per entity type.** The `Set<T>().AsNoTracking().Skip(n).Take(p).ToListAsync(ct)`
  pipeline is built once via `MakeGenericMethod` and cached, so subsequent cycles use
  the cached delegate instead of paying reflection cost per entity.
- **Entities without a `CreatedAt` / `CreatedDate` / `DateCreated` property are
  skipped with a debug log** instead of being assigned `DateTimeOffset.UtcNow` as a
  fallback — that fallback meant such entities never appeared expired and retention
  silently no-op'd for them.
- **`DateTime?` and `DateTimeOffset?` properties are now recognised** as valid
  retention date columns. The previous pattern matched only the non-nullable types.

#### Token-store recovery loop

- **`EfCoreTokenStore.GetOrCreateTokenAsync` retries are bounded (`MaxConflictRetries = 3`).**
  The previous infinite recursion could thrash a calling thread if a concurrent erasure
  loop kept racing against new token creation. Exhausted retries now throw a clear
  `InvalidOperationException` instead.

#### Redis quality of life

- **All `Redis*Async` methods now honour the `CancellationToken`** they accept.
  StackExchange.Redis doesn't accept the token on its async APIs, so we observe it via
  `Task.WaitAsync(cancellationToken)`. The Redis operation still runs to completion
  server-side; only the local wait cancels.
- **`RedisTokenStore.IsHealthyAsync` logs the underlying exception** instead of
  silently returning `false`. The method now takes an optional `ILogger` argument.

#### Streaming exports

- New `BasicAuditExporter.ExportAsCsvToStreamAsync` and `ExportAsJsonToStreamAsync`
  overloads write directly to a caller-supplied `Stream` without buffering the full
  output. Use these for large audit exports — the `string`-returning overloads still
  exist for small datasets.

### EF Core migrations alignment

- Documented the EF Core dedicated-migrations flow in `docs/efcore.md`,
  `tools/migrations/README.md`, and `src/SensitiveFlow.Audit.EFCore/README.md`.
- Fixed `samples/ECommerce.Production.Sample` to apply
  `AuditRecordEntityTypeConfiguration`, and refreshed its checked-in migrations so
  the sample now maps `SensitiveFlow_AuditRecords` with the correct indexes and
  column lengths.
- Updated the packaged audit SQL scripts for SQL Server, PostgreSQL, and SQLite
  to include `PreviousRecordHash` and `CurrentRecordHash`.
- Updated the packaged token-store SQL scripts (all three providers) to include the
  `ExpiresAt` column and `IX_SensitiveFlow_TokenMappings_ExpiresAt` index that the
  `TokenMappingEntityTypeConfiguration` declares but the hand-written scripts had
  been missing. Apps that ran the previous scripts and later enabled token TTL would
  fail with "column does not exist".
- Updated the packaged snapshot SQL scripts (all three providers) to include the
  `Operation` column declared on `AuditSnapshotEntity`.

### DX hardening for production integration

This rollup focuses on making the library safe to drop into apps with their own
DI registrations. The recurring rule: **never silently overwrite the host's
registrations**, and **fail loudly when the user's wiring is incoherent**.

#### Idempotency

- **`AddSensitiveFlow` is now idempotent.** Calling it from multiple modules
  reuses the same `SensitiveFlowOptions` singleton instead of producing
  orphaned instances. Profile/policy mutations accumulate on the shared options.
- **Options POCOs across packages are idempotent.** `SensitiveFlowAuditMiddlewareOptions`,
  `SensitiveLoggingOptions`, `SensitiveFlowValidationOptions`, `DtoMappingOptions`,
  `RoleBasedRedactionOptions`, `HealthAlertingPolicy`, and `AuditAgeTracker` are
  resolved from the existing singleton when present; the configure callback layers
  on top instead of replacing.

#### TryAdd for host-owned services

- `TokenStore.EFCore.AddEfCoreTokenStore` now uses `TryAddScoped` for
  `IPseudonymizer` — no longer overwrites a host-registered `HmacPseudonymizer`.
- `Anonymization.AddTokenPseudonymizer` is `TryAddScoped`.
- `Anonymization.AddHmacPseudonymizer` now constructs via factory so future DI
  hooks (e.g. `ILogger` injection) become possible.
- `TokenStore.Redis.AddRedisTokenStore(connectionString, ...)` uses
  `TryAddSingleton<IConnectionMultiplexer>` — reuses the host's existing Redis
  multiplexer (the recommended StackExchange.Redis pattern) instead of opening a
  second connection.
- `AspNetCore.AddSensitiveFlowAspNetCore` registers `SensitiveFlowAspNetCorePipelineDiagnostics`
  via `TryAddSingleton`. `IAuditContext` is replaced unconditionally (the call's
  explicit purpose is to install `HttpAuditContext`).

#### Fail-fast on incoherent wiring

- **`AddEfCoreAuditOutbox` now throws `InvalidOperationException`** when called
  without an `IAuditStore` registration. Previously it would silently no-op the
  decorator — audit writes would bypass the outbox without warning.

#### IConfiguration binding overloads

New overloads accept `IConfiguration` directly so options can be bound from
`appsettings.json`:

```csharp
// In appsettings.json:
//   { "SensitiveFlow": { "Profile": "Strict" } }

builder.Services.AddSensitiveFlowWeb(
    builder.Configuration.GetSection("SensitiveFlow"),
    opts =>
    {
        opts.UseEfCoreStores(audit, tokens);
        opts.EnableJsonRedaction();
        // ...
    });
```

Available on:
- `AddSensitiveFlow(IConfiguration, Action<SensitiveFlowBuilder>?)` — Audit
- `AddSensitiveFlowWeb(IConfiguration, Action<SensitiveFlowWebOptions>)` — AspNetCore.EFCore
- `AddSensitiveFlowLogging(IConfiguration)` — Logging
- `AddSensitiveFlowJsonRedaction(IConfiguration)` — Json
- `AddSensitiveFlowValidation(IConfiguration)` — Diagnostics

In all of them the fluent configure callback runs **after** the bind, so
programmatic settings win over `appsettings.json`. Unknown profile values fall
back to the default instead of throwing.

#### Conflict warnings via `IStartupFilter`

When `AddSensitiveFlowWeb` detects a host-owned registration that its `TryAdd`
calls will skip, it records a conflict on a new
`SensitiveFlow.Diagnostics.Conflicts.SensitiveFlowConflictReport` singleton.
An `IStartupFilter` replays them as `ILogger` warnings when the app starts
(logger isn't available at DI-registration time — that's why the report is
buffered).

The conflict types and reusable `SensitiveFlowConflictDetector.Detect(services, report)`
live in `SensitiveFlow.Diagnostics` so the `SF-DI-***` codes share a home with
the `SF-CONFIG-***` validator codes — both surface "what's wrong with this DI
graph" from one package.

Codes emitted:
- `SF-DI-001` — pre-existing `IPseudonymizer` registration.
- `SF-DI-002` — pre-existing `IConnectionMultiplexer` (informational; reuse is
  the recommended pattern).
- `SF-DI-003` — pre-existing `IAuditContext` will be **replaced** by
  `HttpAuditContext` when `AspNetCoreContextEnabled` = true.

#### IOptions<T> exposure for binding compatibility

`SensitiveFlowOptions`, `SensitiveLoggingOptions`, `SensitiveFlowAuditMiddlewareOptions`,
and `SensitiveFlowValidationOptions` now also resolve as `IOptions<T>` (same
instance). Apps that use `services.Configure<T>(section)` followed by
`IOptions<T>` injection see the binding applied to the singleton automatically.

#### Late-registered logger providers

New `WrapAllLoggerProvidersWithRedaction()` extension wraps every
`ILoggerProvider` currently in the service collection — call it after late
provider registrations (Serilog, Application Insights, OpenTelemetry) so they
all receive redaction. The original `WrapRegisteredLoggerProviders` was called
during `AddSensitiveFlowWeb` and could miss providers added later.

#### Endpoint filter for per-route redaction

New `SensitiveFlowRedactionEndpointFilter` (registered as singleton by
`AddSensitiveFlowWeb` when `EnableJsonRedaction()` is on). The filter unwraps
`IValueHttpResult<T>` results and re-emits them through a `JsonSerializerOptions`
instance that carries the redaction modifier. Attach via
`endpoints.MapGroup("/api").AddSensitiveFlowRedaction()` when an endpoint
sidesteps the host serializer (custom `JsonSerializerOptions` per call).

The default `ConfigureHttpJsonOptions` pipeline already covers `Results.Ok(obj)`
— the filter is the safety net for endpoints that build their own options.

#### CLI: `sensitiveflow list-codes`

New subcommand prints every documented `SF-CONFIG-***`, `SF-DI-***`,
`SF-CLI-***`, and `SF1010-1012` code with severity and a one-line summary. The
usage banner now lists `list-codes` alongside `scan`.

#### Snapshot tests for diagnostic messages

User-visible messages from `SensitiveFlowConfigurationValidator` and
`SensitiveFlowConflictDetector` are now locked down with exact-string
assertions. Wording changes are intentional contract changes and have to be
acknowledged in the test file (and in this CHANGELOG under "Diagnostic message
changes" going forward).

#### IDE autocomplete for appsettings.json

Published JSON schema at
`https://raw.githubusercontent.com/MateusjsSilva/SensitiveFlow/main/assets/sensitiveflow.appsettings.schema.json`.
Reference it from your `appsettings.json` `"$schema"` field to get IntelliSense
on the `"SensitiveFlow"` section in VS Code, Rider, and Visual Studio. Both
sample apps now reference the schema.

#### One-line wire-up

`AddSensitiveFlowQuickstart(audit, tokens, profile = Balanced)` — provider-agnostic
single-call composition for the most common setup. Accepts the host's choice of
EF Core provider (SqlServer, Sqlite, PostgreSQL, MySql, …) via two
`Action<DbContextOptionsBuilder>` callbacks, then enables audit, JSON redaction,
logging redaction, EF Core interception, ASP.NET Core context, data-subject
export/erasure, validation, and health checks. Apps that need finer control keep
using `AddSensitiveFlowWeb(...)` directly.

#### Fail-fast options validation

New `IValidateOptions<T>` implementations reject configuration that would make
redaction silently broken at runtime:

- `SensitiveLoggingOptionsValidator` — rejects empty `RedactedPlaceholder`.
- `JsonRedactionOptionsValidator` — rejects empty `RedactedPlaceholder`.

Validators are registered via `TryAddEnumerable` so the same module composed
multiple times doesn't multiply validator instances. Triggered via the
`IOptions<T>` resolution path; opt in to startup-time validation by calling
`OptionsBuilder.ValidateOnStart()` on top.

#### Source-generated discovery index

The `SensitiveFlow.SourceGenerators` package now also emits a
`SensitiveDataDiscoveryIndex.RegisterAssembly(...)` call from its
`ModuleInitializer`, providing the per-assembly list of annotated types.
`SensitiveDataDiscovery.Scan(assembly)` consults this index before falling
back to `Assembly.GetTypes()`. In large apps this avoids enumerating thousands
of irrelevant types per startup scan; the fallback ensures behaviour is
unchanged for assemblies that don't ship the generator.

#### Analyzers — DI call order

Three new analyzers detect decorator extensions called before the registration
they wrap, when both calls live in the same method body:

- `SF1010` — `AddEfCoreAuditOutbox` before `AddEfCoreAuditStore` / `AddAuditStore`.
- `SF1011` — `AddCachingTokenStore` before `AddTokenStore` / `AddEfCoreTokenStore` /
  `AddRedisTokenStore`.
- `SF1012` — `AddAuditStoreRetry` before `AddAuditStore` / `AddEfCoreAuditStore`.

Same-method analysis only — cross-method registration flows aren't tracked
(suppress the warning where intentional). All three default to `Warning`
severity.

#### New samples

- **`samples/VerticalSlice.Sample`** — Vertical-slice API with a built-in
  mediator (no MediatR dependency). Each feature is a single file: request,
  response, validator, handler, endpoint. Demonstrates that slices stay free of
  SensitiveFlow APIs.
- **`samples/CleanArchitecture.Sample`** — 4-project Clean Architecture
  (Domain / Application / Infrastructure / Api). The Api project has **no
  reference to any SensitiveFlow package**; the dependency is enforced at the
  csproj level. Infrastructure adapts SensitiveFlow's `IDataSubjectErasureService`
  to an Application-layer port (`IErasureService`).

### Added - SensitiveFlow.Audit

- **`SensitiveFlowBuilder` + `AddSensitiveFlow(Action<SensitiveFlowBuilder>)` unified entry point**: Single fluent builder that replaces the scatter of `AddSensitiveFlowCore` / `AddEfCoreAuditStore` / `AddAuditHashChaining` / `AddHmacPseudonymizer` / `AddSensitiveFlowValidation` calls. Each referenced SensitiveFlow package contributes its own builder extensions (`UseEfCoreAuditStore`, `UseHashChaining`, `UseHmacPseudonymizer`, `UseStartupValidation`, etc.), so IntelliSense surfaces only what is actually installed. Existing `Add*` extensions remain as escape hatches.
- **Builder shortcuts for audit decorators**: `UseAuditStore<TStore>()`, `UseRetry(...)`, `UseHashChaining()`, `UseBuffer(...)`.

### Added - SensitiveFlow.Audit.EFCore

- **`UseEfCoreAuditStore<TContext>()` builder extension** for the user-owned-DbContext overload, plus `UseEfCoreAuditStore(optionsAction)` for the dedicated-`AuditDbContext` flavour. Both auto-register `SensitiveDataAuditInterceptor` via `AddSensitiveFlowEFCore()`, so the interceptor and store ship as a pair.

### Added - SensitiveFlow.Anonymization

- **`UseHmacPseudonymizer(secret)` builder extension** mirroring `AddHmacPseudonymizer`. Auto-registers the rest of the anonymization service surface (erasure, export, validator) via `AddSensitiveFlowAnonymization()`.

### Added - SensitiveFlow.Json

- **`UseJsonRedaction(...)` builder extension** mirroring `AddSensitiveFlowJsonRedaction`. When no policy registry is supplied explicitly, it inherits the shared `SensitiveFlowBuilder.Options.Policies` registry.

### Added - SensitiveFlow.Logging

- **`UseLoggingRedaction(...)` builder extension** mirroring `AddSensitiveFlowLogging`. When no policy registry is supplied explicitly, it inherits the shared `SensitiveFlowBuilder.Options.Policies` registry.

### Added - SensitiveFlow.AspNetCore

- **`UseAspNetCore(opt => ...)` builder extension** mirroring `AddSensitiveFlowAspNetCore`. Wires `IHttpContextAccessor`, `HttpAuditContext` (scoped), and the pipeline diagnostics singleton.

### Added - SensitiveFlow.Diagnostics

- **`UseStartupValidation()` builder extension**: Registers `AddSensitiveFlowValidation` with sensible defaults (`RequireAuditStore = true`, `FailOnError = true`) and accepts an optional callback to tweak them.
- **`SF-CONFIG-015` startup diagnostic**: Scans loaded assemblies for properties carrying `[Redaction(... = OutputRedactionAction.Pseudonymize)]` (any context). When found and no `IPseudonymizer` is registered, emits a Warning naming the offending `Type.Property` and listing two concrete remedies (`AddHmacPseudonymizer` vs `AddTokenPseudonymizer` with `ITokenStore`). Surfaces the misconfiguration at startup instead of waiting for `[PSEUDONYMIZER_UNAVAILABLE]` markers to appear in audit details at runtime.

### Added - SensitiveFlow.Core

- **`INonReversiblePseudonymizer` marker interface**: Sub-interface of `IPseudonymizer` that signals an implementation cannot reverse a token back to the original value (e.g. one-way HMAC hashes). Startup diagnostics use this signal to skip warnings about missing `ITokenStore` registrations, which are only meaningful for reversible pseudonymization.

### Removed - SensitiveFlow.Diagnostics (breaking)

- **`AddSensitiveFlow(this IServiceCollection, Action<SensitiveFlowOptions>?)`** removed in favour of the new builder-based overload. The two were ambiguous when both `SensitiveFlow.Audit.Extensions` and `SensitiveFlow.Diagnostics.Extensions` were imported (both `SensitiveFlowOptions` and `SensitiveFlowBuilder` exposed `UseProfile`). Migration is a one-character change:
  ```csharp
  // before
  services.AddSensitiveFlow(options => options.UseProfile(SensitiveFlowProfile.Strict));
  // after
  services.AddSensitiveFlow(sf => sf.UseProfile(SensitiveFlowProfile.Strict));
  ```
  The builder exposes the same `SensitiveFlowOptions` via `sf.Options` for cases that need direct access to options-only members.

### Changed - Package dependencies

- **`SensitiveFlow.Anonymization`, `SensitiveFlow.Diagnostics`, `SensitiveFlow.Json`, `SensitiveFlow.Logging`, `SensitiveFlow.AspNetCore`, and `SensitiveFlow.Audit.EFCore` now reference `SensitiveFlow.Audit`** to host their `SensitiveFlowBuilder` extensions. Runtime coupling is unchanged — these packages already depended on audit types directly or via reflection — but consumers will see `SensitiveFlow.Audit` appear as a transitive dependency.
- **`SensitiveFlow.Audit.EFCore` now references `SensitiveFlow.EFCore`** so the audit store and the interceptor register together via `UseEfCoreAuditStore`.

### Changed - SensitiveFlow.Anonymization

- **`HmacPseudonymizer` now implements `INonReversiblePseudonymizer`**: No behavioural change — the type already threw `NotSupportedException` from `Reverse()`. The new marker interface lets startup diagnostics distinguish reversible from non-reversible pseudonymizers cleanly.

### Changed - SensitiveFlow.AspNetCore.EFCore

- **`AddSensitiveFlowWeb(...)` now delegates shared setup to `AddSensitiveFlow(sf => ...)` internally**: the high-level web composition remains the recommended first package for ASP.NET Core + EF Core apps, while the builder remains the per-package power-user path. This removes parallel registration logic for profile/policy setup, EF Core audit store + interceptor wiring, ASP.NET Core context, JSON redaction, and logging redaction.

### Fixed - SensitiveFlow.Diagnostics

- **`SF-CONFIG-003` false positive on non-reversible pseudonymizers**: The warning "IPseudonymizer is registered without an ITokenStore" used to fire for any pseudonymizer, including `HmacPseudonymizer`. It now respects the new `INonReversiblePseudonymizer` marker and stays silent when the registered implementation is non-reversible by design.

## [1.0.0-preview.4] - 2026-05-18

### Added - SensitiveFlow.Core & Framework

- **Code quality improvements**: Comprehensive codebase review identifying and addressing threading risks, deadlock vulnerabilities, and developer experience gaps across 20+ packages.
- **`[DataSubjectId]` property attribute** (`DataSubjectIdAttribute`): Mark any property as the audit subject identifier without relying on the `DataSubjectId` / `UserId` name conventions. Cached via `SensitiveMemberCache.GetDataSubjectIdProperty`. Resolution order: `[CompositeDataSubjectId]` → `[DataSubjectId]` → `DataSubjectId`/`UserId` property by name → owned-type owner traversal → throws.
- **`[CompositeDataSubjectId(...)]` attribute**: Support for multi-key entity identification. Enables entities identified by multiple properties (e.g., CustomerId + OrderId) to declare their composite subject identifier. Audit trail keys combine all properties (e.g., `"customerId:123;orderId:456"`).
- **Role-based redaction contexts**: Three new `RedactionContext` values (`AdminView`, `SupportView`, `CustomerView`) for role-specific data visibility in API responses and logs. Developers can now specify different redaction strategies per user role using extended `[Redaction]` attribute.
- **Custom metrics provider** (`CustomMetricsProvider`): Track domain-specific metrics including sensitive field access, redaction duration, and compliance violations. Integrates with OpenTelemetry for export to Prometheus.
- **Metric aggregation service** (`MetricAggregationService`): Pre-compute percentiles, min/max/avg statistics, and histograms from raw measurements. Enables local aggregation before sending to observability platforms.
- **Alert rule templates** (`AlertRuleTemplates`): Six pre-built Prometheus alert rules for common scenarios (high latency, bulk deletes, throughput drop, compliance violations, slow redaction, suspicious access patterns). Exportable as YAML.
- **Compliance reporting service** (`ComplianceReportService`): Generate three types of automated reports: audit frequency (operations/entities/actors), data subject coverage (audit trail gaps), and retention compliance (deletion tracking).
- **Performance baseline service** (`PerformanceBaselineService`): Define performance targets, detect regressions with configurable thresholds, and receive context-aware optimization recommendations.
- **Query optimization advisor** (`QueryOptimizationAdvisor`): Analyze query patterns from audit operations, suggest database indexes based on frequency, and generate SQL index creation statements.
- **Redis token store** (`SensitiveFlow.TokenStore.Redis` package): Distributed pseudonymization token store backed by Redis. Enables token reuse across multiple service instances with optional TTL and automatic expiration. Includes bidirectional mapping (token↔value) with atomic transactions via Lua scripting.
- **Redis microservice sample** (`Redis.Microservice.Sample`): Demonstrates horizontally-scalable REST API for pseudonymization using centralized Redis. Includes health checks, Swagger documentation, and multi-instance deployment examples.
- **Structured property redaction** (`StructuredPropertyRedactor`): Redact sensitive keys in structured log scope dictionaries and bag properties. Configurable via `SensitiveLoggingOptions.SensitivePropertyNames`.
- **Audit trail correlation scope** (`AuditCorrelationScope`): Decorator logger that injects `CorrelationId`, `RequestId`, `TraceId` from `SensitiveFlowCorrelation.Current` into every log scope automatically for request tracing.
- **Redaction performance metrics** (`RedactionMetricsCollector`): Built-in OpenTelemetry counters and histograms tracking redaction frequency by field/action, messages scanned, and operation duration.
- **DTO mapping** (`DtoMappingOptions`, `DtoMapper`): Auto-map entities to non-sensitive DTOs to exclude sensitive fields entirely from API responses.
- **Role-based response redaction** (`RoleBasedRedactionOptions`): Configure different redaction levels per user role; apply via role-aware middleware or filters.
- **Client-controlled redaction level** (`RedactionLevelHeader`): Allow clients to request specific redaction levels via `X-Redaction-Level` HTTP header; validate and apply in middleware.
- **Redaction operation metrics** (`RedactionMetricsCollector`, `RedactionMetric`): Track redaction frequency and latency per field for performance monitoring and optimization.
- **Retention policy validation** (`RetentionPolicyValidator`): Verify that retention policies are properly configured with no missing or invalid entries.
- **Health check performance metrics** (`HealthCheckPerformanceCollector`): Track health check latency, throughput, and success rates for observability.
- **Data quality checking** (`DataQualityChecker`): Detect orphaned records, missing required fields, and duplicate entries for data integrity validation.
- **Health alerting integration** (`HealthAlertingPolicy`): Configure alerts for health check failures with webhook, Slack, or PagerDuty notifications.
- **Audit record age tracking** (`AuditAgeTracker`): Monitor age of oldest audit records and receive recommendations for archival/retention.
- **Semantic-aware code fix suggestions** (`SemanticAnalysisHelper`): Roslyn code fixes analyze context to suggest better masking methods (email, phone, SSN, etc.).
- **Batch fix-all functionality** (`BatchFixProvider`): Fix all violations in file/solution scope instead of one-by-one.
- **Code fix configuration registry** (`CodeFixConfiguration`): Centralized configuration of recognized masking methods and custom patterns.
- **Incremental source generation tracking** (`IncrementalGenerationTracker`): Track generated types and modifications for faster incremental rebuilds.
- **Source generator configuration schema** (`CodeGenerationConfigProvider`): Pre-built setup snippets and configuration documentation generator.
- **Generation performance reporting** (`GenerationPerformanceReporter`): Benchmark metadata extraction and identify bottlenecks.
- **Thread-safe audit store** (`ThreadSafeAuditStore`): ConcurrentBag-based store for multi-threaded test scenarios.
- **Audit fixture snapshots** (`AuditFixtureSnapshotManager`): Save/restore audit state between test runs with metadata.
- **Fluent audit assertions** (`AuditAssertionExtensions`): Intent-revealing test assertions (ShouldHaveAudited, ShouldHaveCreatedEntity, etc.).
- **Custom masking rules** (`IMaskingStrategy` + `MaskingStrategyRegistry`): Pluggable masking strategies with built-in implementations (phone, creditcard, ipaddress). Extensible via `SensitiveLoggingOptions.MaskingStrategies`.
- **Log sampling filter** (`LogSamplingFilter`): Probabilistic sampling of log entries containing sensitive fields to reduce volume in high-throughput scenarios. Configurable rate (0.0–1.0).

### Added - SensitiveFlow.Audit

- **Tamper-evident hash chain** (`HashChainingAuditStore` + `AddAuditHashChaining`): Decorator that auto-fills `AuditRecord.PreviousRecordHash` and `CurrentRecordHash` on every append, producing a SHA-256-linked chain verifiable via `AuditRecordIntegrityHelper.VerifyAuditChain(...)`. Detects deleted, modified, and reordered records. Appends are serialized through a semaphore (chain is inherently sequential), and the last hash is lazy-loaded from the inner store on first use so the chain survives process restarts.
- **Audit streaming for large datasets** (`QueryStreamAsync`): Memory-efficient async enumerable for querying large audit trails without materialization. Supports filtering by entity, operation, actor, data subject, and time range. Essential for exporting 100K+ records or real-time audit monitoring.
- **Anonymization workflow** (`IAnonymizationWorkflow`): Abstraction for handling subject deletion requests. Includes durable anonymization tokens, query-based bulk anonymization, and idempotency checks. Enables GDPR-compliant data subject rights implementation.
- **Multi-format audit export** (`IAuditExporter`): Export audit records as CSV or JSON with optional integrity hashing. Supports streaming exports for large datasets and flexibility in output format selection.
- **Full-text audit search index** (`IAuditSearchIndex`): Query audit records by actor, IP address, or entity type with optional full-text search. Thread-safe in-memory implementation suitable for testing; production deployments can use Elasticsearch or similar.
- **Anomaly detection & alerting** (`IAuditAlertingPolicy`): Detect suspicious patterns including bulk deletes (>50 records), multiple IPs per subject (>3 unique IPs), and access after deletion. Supports custom detection rules via pluggable detectors.

### Added - SensitiveFlow.Audit.EFCore.Outbox

- **Event filtering** (`EventRoutingOptions`): Route different audit record types to different message topics/queues. Case-insensitive type matching with configurable default topic.
- **Dead letter queue** (`DeadLetterQueueOptions`, `DeadLetterQueueEntry`): Handle permanently failed publication attempts. Configurable max retries, exponential backoff, and optional exception details for debugging.
- **Backpressure handling** (`BackpressurePolicy`, `BackpressureManager`): Prevent downstream overload with adaptive backpressure. High/low water marks for pause/resume, batch size limits, and configurable concurrency.

### Added - SensitiveFlow.Audit.Snapshots.EFCore

- **Delta compression** (`DeltaCompressionOptions`, `SnapshotDelta`): Optimize snapshot storage by tracking only changed fields. Support for GZip, Deflate, and Brotli compression with compression ratio tracking.
- **JSON Patch format** (`JsonPatchOperation`, `JsonPatchDocument`): RFC 6902-compliant change representation. Factory methods for all operations (add, remove, replace, move, copy, test) with validation.
- **Version control** (`SnapshotVersion`, `SnapshotBranch`): Git-like history tracking with parent-child relationships, branching, merge commits, and reversibility tracking.

### Added - SensitiveFlow.EFCore

- **Owned-type owner traversal in audit interceptor** (`SensitiveDataAuditInterceptor.FindOwnerEntry`): When an EF Core owned entity has no `DataSubjectId` of its own, the interceptor walks the `ChangeTracker` to find the owner and inherits the subject id from there. Audit records for `CustomerProfile` now correctly correlate to the `Customer` instead of throwing "no data subject identifier."
- **Raw SQL interceptor** (`RawSqlAuditOptions`, `RawSqlAuditRecord`): Audit raw SQL command executions with query hash deduplication. Optional parameter capture, execution plan tracking, and exclusion patterns for monitoring queries.
- **EF Core migrations support** (`MigrationAuditOptions`, `MigrationAuditRecord`): Track schema and data migration changes. Captures column additions/removals, data operation details, and migration sequencing.
- **Record compression** (`RecordCompressionOptions`, `CompressedAuditRecord`): Aggregate multiple audit changes per subject/session. Time-based and count-based compression strategies with operation aggregation.
- **Replay testing with fixtures** (`AuditReplayFixture`, `ReplayTestBuilder`, `AuditSnapshot`, `EntitySnapshot`): Capture and replay audit scenarios for testing. Fluent builder API with validation and metadata support.

### Added - SensitiveFlow.AspNetCore

- **User session tracking** (`SessionIdExtractor`): Extract HTTP session IDs for request correlation. Safe extraction with no exceptions if sessions aren't configured. Opt-in via `SensitiveFlowAuditMiddlewareOptions.TrackSessionId`.
- **Request correlation IDs** (`CorrelationIdOptions`): Propagate and auto-generate correlation IDs from `X-Correlation-ID` header. Configurable header name and auto-generation behavior.
- **Tenant isolation** (`TenantIdOptions`): Extract tenant ID from claims or headers for multi-tenant audit scoping. Supports claim name and header name configuration with precedence rules.
- **Custom claim extraction** (`ActorIdClaimOptions`): Replace hard-coded claim names with configurable ordered list. First matching claim wins; falls back to `Identity.Name` if no claims match.
- **IP masking** (`IpMaskingOptions`, `IpMaskingHelper`): Mask last octet of IPv4 (or last group of IPv6) instead of pseudonymization. Non-reversible, privacy-preserving alternative to token-based anonymization.
- **`HttpAuditContext` enhancements**: New virtual properties `SessionId`, `CorrelationId`, `TenantId` for accessing extracted audit context. Updated `ActorId` to use configurable claim names.

### Added - SensitiveFlow.Json

- **Conditional redaction by role** (`IRedactionContextResolver`, `ClaimsPrincipalRedactionContextResolver`): Resolve which `RedactionContext` applies during JSON serialization based on current context. Built-in resolver maps `ClaimsPrincipal` roles to context values (`AdminView`, `SupportView`, `CustomerView`). Enables role-based JSON filtering without external dependencies.
- **Custom masking strategies** (`IJsonMaskingStrategy`, `JsonMaskingStrategyRegistry`): Pluggable masking strategies for JSON properties with built-in implementations (email, phone, creditcard, ssn, ipaddress). Extensible registry allows custom domain-specific masking.
- **Lazy redaction** (`LazyRedactionWrapper<T>`): Defer masking until actual serialization occurs. Beneficial for large object graphs where many properties are never serialized. Reduces unnecessary computation in Newtonsoft.Json scenarios.
- **Schema stripping for OpenAPI** (`SensitiveDataSchemaFilter`): Standalone utility to identify sensitive properties that would be redacted in a given context. No Swashbuckle dependency—integrate into your own `ISchemaFilter` for documentation.
- **JSON redaction metrics** (`IJsonRedactionMetricsCollector`, `JsonRedactionMetricsCollector`): OpenTelemetry-backed counters for tracking JSON redaction events, duration, and property serialization. Counters: `sensitiveflow_json_redaction_total`, `sensitiveflow_json_properties_serialized_total`, and `sensitiveflow_json_redaction_duration_ms` histogram.

### Added - SensitiveFlow.TokenStore

- **Token expiration service** (`TokenExpirationService<TContext>`): Manage token lifespan with configurable TTL and automatic cleanup. Supports `PurgeExpiredAsync()` and `GetExpiredCountAsync()` operations on mappings with `ExpiresAt` timestamp.
- **Token salting strategies** (`ITokenSaltStrategy`, `PlainTextSaltStrategy`, `PrefixSaltStrategy`, `TokenSaltStrategyRegistry`): Contextual salt support for ensuring the same value produces different tokens in different contexts. Built-in registry for named strategy registration and retrieval.
- **Token key rotation service** (`TokenKeyRotationService<TContext>`): Bulk token migration when pseudonymization scheme changes. Supports `GetAllTokensAsync()`, `ReplaceTokenAsync()`, `BulkReplaceAsync()`, and `DeleteAsync()` operations.
- **Token audit trail** (`TokenAuditOperation`, `TokenAuditRecord`, `ITokenAuditSink`, `InMemoryTokenAuditSink`, `AuditingTokenStore`): Track token operations (Created, Resolved, Expired) without storing original values. Decorator pattern for transparent integration with existing `ITokenStore` implementations.
- **`TokenMappingEntity.ExpiresAt` column**: Optional nullable timestamp for token expiration. Indexed for efficient cleanup queries.

### Added - SensitiveFlow.Retention

- **Incremental scheduling** (`IRetentionRunTracker`, `RetentionRunTracker`): Track last successful retention run per policy key to avoid reprocessing. Thread-safe in-memory implementation using `ConcurrentDictionary` for policy-level run state persistence.
- **Parallel policy execution** (`ParallelRetentionExecutor`): Execute multiple independent retention batches concurrently via `Task.WhenAll`. Merges execution reports by concatenating entries and aggregating counts.
- **Retention analytics** (`RetentionAnalyticsCollector`, `RetentionRunRecord`, `RetentionTrendSummary`): Track and analyze retention execution metrics including total runs, anonymized fields, deletion pending counts, duration, and peak runs. Thread-safe analytics collection with trend summarization.
- **Selective re-anonymization** (`RetentionReAnonymizer`): Re-anonymize entities matching a predicate condition without requiring full retention period expiration. Enables on-demand remediation workflows.
- **Archive tiering** (`IRetentionArchiveProvider`, `InMemoryRetentionArchiveProvider`): Abstraction for cold storage of archived entities. In-memory reference implementation; production deployments can target S3, Azure Blob, or similar.
- **Notification templates** (`RetentionNotificationTemplate`, `RetentionNotificationChannel`): Configurable alert templates with placeholder substitution (`{AnonymizedCount}`, `{DeletePendingCount}`, `{RunAt}`). Support for Email, Slack, and Webhook channels.
- **Retention analytics reporting** (`RetentionReportGenerator`): Generate formatted reports from retention metrics in text, CSV, and JSON formats. Supports trend summaries and detailed execution history exports.

### Added - SensitiveFlow.Analyzers

- **Generic `ILogger<T>` support**: Analyzer SF0001 now correctly detects sensitive data logging on `ILogger<T>` generic type parameters, not just non-generic `ILogger`.
- **Attribute-based suppression** (`[SensitiveFlowIgnoreAttribute]`): Properties marked with `[SensitiveFlowIgnoreAttribute]` are excluded from all analyzer diagnostics (SF0001, SF0002, SF0006). Enables targeted opt-out for properties intentionally containing sensitive data without masking.
- **Cross-assembly sensitive data detection**: Analyzers detect `[PersonalData]` and `[SensitiveData]` attributes from referenced assemblies, enabling analysis of shared domain libraries with built-in sensitive data annotations.
- **Custom masking method recognition**: Analyzer recognizes any method name containing `Mask`, `Redact`, `Anonymize`, `Pseudonymize`, or `Hash` (case-insensitive) as a sanitization call, suppressing SF0001 and SF0002 diagnostics automatically.

### Added - SensitiveFlow.Tool

- **Interactive wizard** (`SetupWizardOptions`, `SetupWizardResult`): Guided project setup with database selection, sample generation, and configuration scaffolding. File creation tracking and detailed reporting.
- **CI/CD integration** (`CiCdExitCodePolicy`, `CiCdGateCheckResult`, `GateCheckIssue`): Pipeline gate integration with customizable exit codes. Severity-based filtering, failure reports in multiple formats (JSON/XML/HTML/Markdown).
- **Configuration scaffolding** (`ConfigurationScaffolder`, `ScaffoldingOptions`): Generate boilerplate code templates (Minimal/Standard/Full). Service registration, sample entities, DbContext configuration, EditorConfig rules, and JSON redaction examples.
- **Diff reports** (`DiffReport`, `FieldChange`, `RedactionRuleChange`, `ConfigurationChange`): Compare before/after snapshots with risk assessment. Tracks entity/field changes, redaction rule modifications, and breaking changes.
- **Performance analysis** (`RedactionBenchmark`, `BenchmarkOptions`): Measure redaction overhead across modes. Throughput calculation, per-record timing, overhead percentage, and performance impact classification.

### Added - SensitiveFlow.Anonymization

- **Incremental exports** (`ExportDeltaTracker`, `IncrementalExportOptions`): Export only changes since last request. Snapshot-based tracking with versioning, timestamp comparison, and configurable expiration policies.
- **Streaming large exports** (`StreamingExporter`, `StreamingExportOptions`): Memory-efficient processing of gigabytes of data. JSON Lines and CSV output formats with configurable buffer sizes and memory thresholds.
- **Automated export workflow** (`IExportWorkflow`, `ExportWorkflowOptions`, `ExportWorkflowResult`): End-to-end delivery automation. Multi-channel delivery (Email, Portal, SFTP), automatic archival, encryption, timeout handling, and delivery tracking.
- **Linked data discovery** (`LinkedDataDiscovery`, `LinkedDataDiscoveryOptions`): Find related data subjects via foreign key relationships. Traversal depth control, type exclusion, reverse navigation support, and cycle detection via caching.
- **Anonymization validation** (`AnonymizationValidator`, `AnonymizationValidationOptions`, `AnonymizationValidationResult`): Verify anonymization effectiveness using k-anonymity and l-diversity metrics. Equivalence class analysis and distinct sensitive value tracking.
- **Audit trail export** (`AuditTrailExporter`, `AuditRecord`, `AuditTrailExportData`, `AuditTrailExportOptions`): Include audit records in data subject exports. Operation aggregation, actor uniqueness tracking, date range filtering, and retention policy integration.

### Added - SensitiveFlow.Audit.EFCore

- **Hash chain columns persisted** (`AuditRecordEntity.PreviousRecordHash`, `AuditRecordEntity.CurrentRecordHash`): Two nullable `string` columns added to the EF Core persistence shape and mapped in `AuditRecordEntityTypeConfiguration`. Empty when the hash-chaining decorator (`AddAuditHashChaining`) is not in use; populated automatically when it is. Backward-compatible — existing schemas need a single `AddColumn` migration.
- **Immutable snapshots** (`ImmutableSnapshot`, `SnapshotOptions`): Append-only audit state snapshots with SHA256 content integrity verification. Compression support, version tracking, and on-read verification.
- **Encryption at rest** (`EncryptedAuditRecord`, `EncryptionOptions`): Transparent field-level encryption for sensitive audit data. Multiple algorithms (AES-256-GCM, AES-256-CBC, ChaCha20-Poly1305), key management integration (Local, Azure KeyVault, AWS KMS), automatic key rotation.
- **Query builder** (`AuditQueryBuilder`, `AuditQueryBuilderResult`): Fluent API for constructing complex audit queries. Multi-criteria filtering (subject, date range, entity, operation, actor), pagination, flexible sorting.
- **Real-time alerts** (`RealTimeAlertPolicy`, `AlertEvent`, `AlertPatternType`, `AlertSeverity`): Detect suspicious patterns in real-time. Pattern types: BulkDelete, MultipleIps, UnusualHour, FailedAccess, DataExport. Threshold-based triggering, severity levels, multi-channel notifications.
- **Compression** (`AuditRecordCompression`, `CompressionOptions`, `CompressedAuditBatch`): Storage-efficient archival of old records. Multiple algorithms (GZip, Deflate, Brotli), compression ratio tracking, batch operations with decompression.
- **Replication** (`ReplicationOptions`, `ReplicationStatus`, `ReplicationStrategy`): Multi-region high availability for audit trails. Strategies: Synchronous, Asynchronous, EventualConsistency. Multiple replica connections, automatic retry with backoff, consistency verification, replica status tracking.

### Added - Extension Methods (DI Registration)

- **`AddSensitiveFlowCore()`**: Foundational DI registration marker. All higher-level packages build on this call. Idempotent and suitable as the first SensitiveFlow registration.
- **`AddSensitiveFlowAnonymization()`**: Aggregating registration for anonymization package. Registers `IDataSubjectErasureService`, `IDataSubjectExporter`, `AnonymizationValidator`, and `ExportDeltaTracker` in a single call without requiring store/pseudonymizer selection.
- **`AddHmacPseudonymizer(secretKey)`**: Convenience method for registering `HmacPseudonymizer` with a secret key. Deterministic, non-reversible pseudonymization suitable for join keys across systems.

### Added - Production Sample & Integration Tests

- **ECommerce.Production.Sample**: Complete production-ready e-commerce application demonstrating all SensitiveFlow features. Includes REST API with CRUD operations, automatic audit trail via EF Core interceptor, GDPR data export with linked data discovery, anomaly detection (bulk delete, multiple IPs), anonymization validation (K-anonymity, L-diversity), and comprehensive configuration examples.
- **Scalar interactive API documentation**: Added Scalar UI for interactive API exploration with request/response examples. Includes comprehensive OpenAPI spec with all endpoints, request/response schemas, and redaction behavior documentation.
- **Enhanced XML documentation**: Updated all controller endpoint XML docs with detailed remarks explaining redaction strategies, soft delete behavior, partial update support, and audit trail integration.
- **Production-ready infrastructure**: Docker Compose setup with SQL Server, Redis, and Prometheus. Full health checks, Prometheus metrics export for Kestrel and HTTP requests, and automated database migrations with seed data.
- **Integration test suites**: `AnonymizationIntegrationTests.cs` (191 tests covering incremental export tracking, streaming exports, linked discovery, anonymization validation) and `EFCoreIntegrationTests.cs` (91 tests covering snapshot integrity, encryption, query building, alerts, compression, replication).
- **Documentation updates**: Added "Advanced Features" sections to `docs/anonymization.md`, `docs/audit.md`, and `docs/efcore.md` with code examples and performance characteristics. All sections reference `BENCHMARK_SUMMARY.md` for performance baselines.

### Changed

- **`SensitiveDataAuditInterceptor` registered as singleton with per-call DI resolution**: The interceptor is now singleton-safe. `IAuditContext` and `IPseudonymizer` are resolved on every `SaveChanges` from the active `DbContext`'s `CoreOptionsExtension.ApplicationServiceProvider`, so request-scoped implementations (e.g. `HttpAuditContext`) still flow correctly even though the interceptor itself is shared.
  - **Reason**: Previously caused a captive-dependency deadlock when `AddDbContext` and `AddDbContextFactory` were both registered on the same context — the singleton store needed `IDbContextFactory<T>`, which built `DbContextOptions<T>`, which ran the user's options callback, which resolved the singleton interceptor that depended on the store. Eager resolution closed the cycle.
  - **Migration**: No code change required. Construction-time `IAuditContext` / `IPseudonymizer` arguments are preserved as fallbacks for tests and non-DI scenarios.
- **`EfCoreAuditStore<TContext>` accepts a deferred factory accessor** (`Func<IDbContextFactory<TContext>>`): The store now stores a factory accessor instead of the factory instance and only invokes it when an audit record is actually appended. Breaks the DI cycle described above by deferring `IDbContextFactory<T>` resolution past initial singleton wiring. The original direct-factory constructor remains available.
- **Audit `details` field disambiguates fallback reasons** (`SensitiveDataAuditInterceptor`): When a `[Redaction(Audit = ...)]` is configured but the action can't produce a real value, the `AuditRecord.Details` string now uses three distinct markers so misconfiguration is diagnosable at a glance:
  - `[NULL]` — the source property value itself was null/empty (column nullable, request field omitted, etc.).
  - `[REDACTED]` — the configured action was `Redact` and ran successfully (intentional hide).
  - `[PSEUDONYMIZER_UNAVAILABLE]` — the configured action was `Pseudonymize` but no `IPseudonymizer` is registered in the application service provider (wiring issue).
  - **Reason**: Previously all three cases collapsed to `[REDACTED]`, making it impossible to tell apart "data was missing" from "DI not wired" from "intentional redaction."
- **SF0003 severity elevated to Error**: Entity with sensitive data now **must** declare `DataSubjectId` or `[CompositeDataSubjectId]` at compile-time. Previously a Warning, now a compilation blocker to prevent audit trail gaps.
- `TokenPseudonymizer.Pseudonymize()` and `TokenPseudonymizer.Reverse()` marked as `[Obsolete]` with detailed migration guidance to async alternatives (`PseudonymizeAsync`, `ReverseAsync`).
  - **Reason**: Sync-over-async pattern using `GetAwaiter().GetResult()` causes deadlocks in ASP.NET Core under high concurrency.
  - **Migration**: Use async methods in all web/async contexts. Sync methods remain functional in console apps and Windows services for backwards compatibility.
- `SensitiveDataAuditInterceptor` class-level documentation enhanced with prominent warnings about threading risks when using sync `SaveChanges()` override in ASP.NET Core.
  - Always use `DbContext.SaveChangesAsync()` in production for safe audit flushing.

### Improved

- `HmacPseudonymizer.Reverse()` and `ReverseAsync()` exception documentation now lists concrete alternatives:
  - Use `TokenPseudonymizer` for reversible pseudonymization with persistent token store
  - Maintain custom HMAC→value lookup table for reversal capability
  - Use `DataSubjectExporter` for consistent masking without full reversal
- Exception messages provide clearer guidance on why HMAC-based reversal is cryptographically impossible.
- `StringAnonymizationExtensions.Pseudonymize()` adds documentation note about sync method wrapping; developers using async contexts should call `PseudonymizeAsync()` directly on the pseudonymizer.

### Security

- Explicit warnings for sync-over-async threading vulnerabilities reduce likelihood of production deadlock incidents.

## [1.0.0-preview.3] - 2026-05-11

### Added

- **Durable audit outbox framework**: `IDurableAuditOutbox` contract with `DequeueBatchAsync`, `MarkProcessedAsync`, `MarkFailedAsync` for production-grade delivery guarantees.
- **Audit outbox entries**: `AuditOutboxEntry` model tracking attempts, timestamps, errors, and dead-letter status for reliable retry logic.
- **Outbox publisher abstraction**: `IAuditOutboxPublisher` for pluggable downstream delivery (SIEM, webhooks, event buses, etc.).
- **Audit outbox dispatcher**: `AuditOutboxDispatcher` background service with configurable polling, exponential backoff, and dead-lettering.
- **Metrics & diagnostics**: New diagnostic codes SF-CONFIG-013 (in-memory outbox outside Development) and SF-CONFIG-014 (durable outbox without publishers).
- **Health checks**: `AuditOutboxHealthCheck` detects in-memory outbox usage in production.
- **EF Core durable outbox** (`SensitiveFlow.Audit.EFCore.Outbox` package): `EfCoreAuditOutbox` with transactional guarantees (audit + outbox in single SaveChanges).
- **Audit outbox diagnostics class**: `SensitiveFlowAuditDiagnostics` tracks enqueued/dispatched/failed/dead-lettered/pending record counts.

### Deprecated

- `InMemoryAuditOutbox` — use `AddEfCoreAuditOutbox()` or custom `IDurableAuditOutbox` for production.
- `AddInMemoryAuditOutbox()` — same guidance as above.

### Changed

- Audit store decorator `OutboxAuditStore` now reports metrics via `SensitiveFlowAuditDiagnostics`.
- `SensitiveFlowConfigurationValidator` now checks for in-memory outbox outside Development (SF-CONFIG-013).
- Docs: `docs/audit.md` updated with at-least-once vs at-most-once delivery matrix and production-ready outbox patterns.

### Security

- Durable outbox prevents audit record loss on process restart or failure.
- Transactional outbox pattern ensures audit writes and outbox enqueuing happen atomically.

## [1.0.0-preview.2] - 2026-05-10

### Added

- Logo (`assets/logo.png`) added to repository and configured as `PackageIcon` for all NuGet packages.
- `SECURITY.md` with supported versions table, vulnerability reporting process, and security scope.
- `CODE_OF_CONDUCT.md` (Contributor Covenant 2.1).
- `RELEASE.md` with full versioning scheme and publishing process.
- Disclaimer in README: "SensitiveFlow is a tool to help you manage sensitive data safely, not a guarantee of complete data protection by itself."
- New README badges: Container Tests, NuGet Downloads, .NET 8 | 9 | 10.

### Changed

- CI matrix now includes `net9.0` alongside `net8.0` and `net10.0`.
- All GitHub Actions workflows force Node.js 24 (`FORCE_JAVASCRIPT_ACTIONS_TO_NODE24=true`) to resolve deprecation warnings.
- Container tests moved out of `ci.yml` into dedicated `container-tests.yml` (manual + weekly) and `release.yml` (before publish).
- `bug_report.md` issue template translated to English.
- `CONTRIBUTING.md` updated with link to `RELEASE.md`.
- CI optimized: PRs run only `net10.x` for fast feedback; pushes to `main`/`develop` run full matrix (`net8.x`, `net9.x`, `net10.x`).

## [1.0.0-preview.1] - 2026-05-10

### Added

- `SensitiveFlow.Audit` - `RetryingAuditStore` decorator with bounded exponential backoff for transient append failures; opt-in via `AddAuditStoreRetry`.
- `SensitiveFlow.Audit.EFCore` - durable EF Core implementation of `IAuditStore`/`IBatchAuditStore` with maintenance helper for audit log retention.
- `SensitiveFlow.Anonymization` - `IDataSubjectErasureService` and `RedactionErasureStrategy` for right-to-be-forgotten flows; opt-in via `AddDataSubjectErasure`.
- `SensitiveFlow.Analyzers.CodeFixes` - quick-fix providers for SF0001/SF0002 that wrap sensitive expressions with `.MaskEmail()` / `.MaskPhone()` / `.MaskName()` based on the member name.
- `SensitiveFlow.Analyzers` - new SF0003 rule for entities with sensitive members missing `DataSubjectId`/`UserId`.
- `SensitiveFlow.Diagnostics` - OpenTelemetry bridge emitting `ActivitySource` spans and `Meter` metrics for audit/log redaction.
- `SensitiveFlow.Retention` - `RetentionExecutor` to auto-apply `AnonymizeOnExpiration` and report pending delete/notify/block actions.
- `SensitiveFlow.SourceGenerators` - source generator for precomputing sensitive/retention member metadata.
- `SensitiveFlow.TestKit` - xUnit conformance base classes (`AuditStoreContractTests`, `TokenStoreContractTests`) for validating custom store implementations.
- `SensitiveFlow.Core` - `SensitiveMemberCache` shared reflection cache used by the EF Core interceptor and the retention evaluator (eliminates per-call `GetProperties` / `Attribute.IsDefined` cost).
- `SensitiveFlow.Benchmarks` - real BenchmarkDotNet suites for masking, pseudonymization, and reflection caching.
- Sample: Redis-backed `ITokenStore` implementation for distributed pseudonymization.
- `SensitiveFlow.TokenStore.EFCore` - durable EF Core implementation of `ITokenStore` with unique index for concurrency-safe `GetOrCreateTokenAsync`; registers `TokenPseudonymizer` as `IPseudonymizer` automatically.
- `SensitiveFlow.Audit.Snapshots.EFCore` - durable EF Core implementation of `IAuditSnapshotStore` with `SnapshotDbContext` and indexes optimized for aggregate and data-subject queries.
- `BufferedAuditStore` - health checks via `GetHealth()` returning `BufferedAuditStoreHealth` (pending/dropped/flush failures/isFaulted); OpenTelemetry metrics: `sensitiveflow.audit.buffer.pending` (gauge), `.dropped` (counter), `.flush_failures` (counter).
- Container tests: SQL Server (`SqlServerAuditStoreContainerTests`) and Redis (`RedisTokenStoreContainerTests` with atomic Lua scripts) added alongside existing PostgreSQL coverage.

### Changed

- **(Breaking)** `SensitiveDataAuditInterceptor` now requires the entity to expose `DataSubjectId` (or the `UserId` legacy alias). Falling back to a database-generated `Id` was removed: EF providers can assign auto-increment keys before the interceptor runs, which silently grouped unrelated audit rows under whatever `Id` the database happened to allocate. Add a `DataSubjectId` to your entities before upgrading.
- `RetentionDataAttribute.Years` and `Months` now reject negative values with `ArgumentOutOfRangeException`.
- `HmacPseudonymizer` now validates `secretKey` by UTF-8 byte length (>=32 bytes) instead of character count, matching the SHA-256 digest size precisely.
- `HmacPseudonymizer.ReverseAsync` returns a faulted task instead of throwing synchronously, so async callers observe the failure via the task and not via the call site.
- `RedactingLogger` rebuilds the rendered message from `{OriginalFormat}` using the redacted structured values; the previous global string-replace approach corrupted unrelated fields when a sensitive value happened to appear as a substring.
- `HttpAuditContext.ActorId` now also checks `ClaimTypes.NameIdentifier` (the default Microsoft mapping for the `sub` claim) before falling back to `Identity.Name`.
- `HashStrategy` switches from `salt + value` concatenation to `HMAC-SHA256(salt, value)` when salted, eliminating the `("salt","value")` vs `("saltv","alue")` ambiguity.
- `StringAnonymizationExtensions.PseudonymizeHmac` caches `HmacPseudonymizer` instances per secret key.
- Sample `EfCoreTokenStore` adds a unique index on `Value` and recovers from concurrent insert collisions.
- Sample/EF Core: SHA-256 hex now uses `Convert.ToHexStringLower` on .NET 9+ (faster, less allocation) and falls back to `Convert.ToHexString().ToLowerInvariant()` on .NET 8.

### Initial Package Surface

- `SensitiveFlow.Core` package with:
  - Attributes: `PersonalData`, `SensitiveData`, `EraseData`, `RetentionData`, `InternationalTransfer`
  - Enums: `DataCategory`, `ProcessingPurpose`, `LegalBasis`, `SensitiveLegalBasis`, `ProcessingAgentRole`, `ProcessingPrinciple`, `DataSubjectKind`, `AnonymizationType`, `RiskLevel`, `TransferCountry`, `SafeguardMechanism`, `RetentionPolicy`, `DataSubjectRequestType`, `DataSubjectRequestStatus`, `AuditOperation`, `IncidentNature`, `IncidentSeverity`, `IncidentStatus`
  - Interfaces: `IAnonymizer`, `IPseudonymizer`, `IDataSubject`, `IConsentStore`, `IAuditStore`, `IProcessingInventory`, `IIncidentStore`
  - Models: `ConsentRecord`, `AuditRecord`, `DataSubjectRequest`, `ProcessingOperationRecord`, `DataSharingRecord`, `IncidentRecord`
  - Exceptions: `ConsentNotFoundException`, `DataNotFoundException`, `InternationalTransferNotAllowedException`, `RetentionExpiredException`
- CI/CD workflows: `ci.yml`, `release.yml`, `codeql.yml`
- Issue templates and pull request template
- `.editorconfig` with C# coding conventions
- Central Package Management via `Directory.Packages.props`
- Multi-target: `net8.0`, `net9.0`, and `net10.0`
- Documentation: getting-started, attributes, legal-bases, consent, audit, data-subject-rights, retention, data-map, incidents, ripd, international-transfer, efcore, aspnetcore, migration




