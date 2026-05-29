# EF Core Integration

`SensitiveFlow.EFCore` provides a `SaveChangesInterceptor` that automatically emits `AuditRecord` entries for every sensitive field mutation, without any manual instrumentation.

## How it works

`SensitiveDataAuditInterceptor` hooks into `SavingChangesAsync` (and its synchronous counterpart). Before EF Core commits the changes, it:

1. Filters `ChangeTracker.Entries()` to only entities in `Added`, `Modified`, or `Deleted` state **that have at least one sensitive property** — non-sensitive entities are skipped without allocating a list entry.
2. For each remaining entity, retrieves the cached sensitive property list from `SensitiveMemberCache` (no reflection scan per call).
3. For `Modified` entities, skips properties that were not actually changed (`IsModified == false`).
4. Creates one `AuditRecord` per sensitive field and appends it to `IAuditStore` after `SaveChanges` succeeds.

## ⚠️ Threading Safety — Always use SaveChangesAsync in ASP.NET Core

The interceptor has **sync and async variants** of the SaveChanges hook. **In production web applications, always use `DbContext.SaveChangesAsync()`** — the sync override (`SaveChanges()`) blocks the calling thread during async I/O (audit record flushing), which can cause deadlocks under high concurrency.

### What to do

✅ **ASP.NET Core and web APIs (recommended):**
```csharp
// ✅ Safe and correct
await dbContext.SaveChangesAsync(cancellationToken);
```

✅ **Console apps, Windows services, offline batch processing:**
```csharp
// ✅ Safe in single-threaded contexts
dbContext.SaveChanges();  // Sync override, acceptable here
```

❌ **ASP.NET Core with sync SaveChanges:**
```csharp
// ❌ CAUSES DEADLOCK under concurrent requests
dbContext.SaveChanges();  // Blocks thread, audit I/O is async
```

The sync override is provided for backwards compatibility in offline scenarios only.

## Registration

For a full ASP.NET Core + EF Core app, start with
`AddSensitiveFlowWeb(...)` from `SensitiveFlow.AspNetCore.EFCore`. Its
`UseEfCoreAuditStore(...)` option now routes through the same builder shortcut
used below, so the audit store and interceptor are registered together.

For per-package setup:

> **Recommended:** use the unified builder — `UseEfCoreAuditStore<TContext>()` auto-registers the interceptor (`AddSensitiveFlowEFCore`) plus the audit store in the right order:
>
> ```csharp
> builder.Services.AddSensitiveFlow(sf => sf.UseEfCoreAuditStore<AppDbContext>());
> ```
>
> See [audit.md](audit.md#unified-registration-recommended) for the full builder surface.

If you need the lowest-level granular registrations:

```csharp
// Register your durable IAuditStore, then the interceptor.
builder.Services.AddEfCoreAuditStore<AppDbContext>();
builder.Services.AddSensitiveFlowEFCore();
```

### Migrations assembly for dedicated audit contexts

When you use the standalone `AuditDbContext`, `dotnet ef migrations add` defaults to the
assembly that contains `AuditDbContext` (`SensitiveFlow.Audit.EFCore`). That assembly lives
inside the package, so your app cannot write migrations there.

Point EF Core at a migrations assembly you own:

```csharp
var auditMigrationsAssembly = typeof(MyAuditMigrationsMarker).Assembly.GetName().Name;

builder.Services.AddSensitiveFlow(sf => sf.UseEfCoreAuditStore(audit =>
    audit.UseSqlServer(
        builder.Configuration.GetConnectionString("Audit"),
        sql => sql.MigrationsAssembly(auditMigrationsAssembly))));
```

The same pattern works without the builder shortcut:

```csharp
var auditMigrationsAssembly = typeof(MyAuditMigrationsMarker).Assembly.GetName().Name;

builder.Services.AddEfCoreAuditStore(audit =>
    audit.UseNpgsql(
        builder.Configuration.GetConnectionString("Audit"),
        npgsql => npgsql.MigrationsAssembly(auditMigrationsAssembly)));
```

Then generate migrations from your app or a dedicated migrations project:

```bash
dotnet ef migrations add InitialAudit --context AuditDbContext
dotnet ef database update --context AuditDbContext
```

Then wire the interceptor into your `DbContext`:

```csharp
builder.Services.AddDbContext<AppDbContext>((provider, options) =>
{
    options.UseSqlServer(connectionString);
    options.AddInterceptors(provider.GetRequiredService<SensitiveDataAuditInterceptor>());
});
```

## IAuditContext

`IAuditContext` provides the per-request `ActorId` and `IpAddressToken` that the interceptor attaches to every audit record.

By default, `AddSensitiveFlowEFCore` registers `NullAuditContext`, which returns `null` for both properties. This is safe and works without an HTTP pipeline.

### Using the HTTP context

To enrich audit records from ASP.NET Core, register `HttpAuditContext`:

```csharp
builder.Services.AddSensitiveFlowEFCore();
builder.Services.AddSensitiveFlowAspNetCore(); // replaces NullAuditContext with HttpAuditContext
```

### Custom implementation

```csharp
public sealed class MyAuditContext : IAuditContext
{
    private readonly ICurrentUserService _user;

    public MyAuditContext(ICurrentUserService user) => _user = user;

    public string? ActorId => _user.UserId;
    public string? IpAddressToken => null;
}

builder.Services.AddSensitiveFlowEFCore();
builder.Services.AddScoped<IAuditContext, MyAuditContext>();
```

## What gets audited

Only properties explicitly annotated with `[PersonalData]` or `[SensitiveData]` are audited. Public fields without these attributes are silently ignored.

```csharp
public class Order
{
    public int Id { get; set; }
    public string DataSubjectId { get; set; } = string.Empty;

    [PersonalData(Category = DataCategory.Contact)]
    public string Email { get; set; } = string.Empty;   // audited

    [SensitiveData(Category = SensitiveDataCategory.Financial)]
    public string CardToken { get; set; } = string.Empty; // audited

    public string OrderNumber { get; set; } = string.Empty; // NOT audited
}
```

## Operation mapping

| EF Core entity state | AuditOperation |
|----------------------|----------------|
| `Added` | `Create` |
| `Modified` | `Update` |
| `Deleted` | `Delete` |

## Bulk updates and raw SQL

`SensitiveDataAuditInterceptor` only sees writes that go through `SaveChanges`. EF Core's bulk operations translate directly to SQL and bypass the `ChangeTracker`, so they would silently drop audit records on annotated entities. Raw SQL is in the same category.

### Auditing `ExecuteUpdate` and `ExecuteDelete`

Use `ExecuteUpdateAuditedAsync` and `ExecuteDeleteAuditedAsync` from `SensitiveFlow.EFCore.BulkOperations` whenever you need to bulk-mutate entities that carry `[PersonalData]` or `[SensitiveData]`:

```csharp
using SensitiveFlow.EFCore.BulkOperations;

var affected = await db.Customers
    .Where(c => c.Status == "Inactive")
    .ExecuteUpdateAuditedAsync(
        setters => setters.SetProperty(c => c.Email, "redacted@example.com"),
        auditStore,
        auditContext);
```

The helpers issue a single `SELECT` for the affected `DataSubjectId` values, run the bulk modification, and then emit one `AuditRecord` per (subject, annotated field) pair — matching the granularity of a `SaveChanges`-based update.

Setters that target non-annotated columns produce no audit records, so you can mix sensitive and non-sensitive updates in one call without inflating the audit trail. If the entity has no annotated members the helper forwards directly to EF Core with no prefetch.

### Cost guard

The prefetch and audit fan-out are bounded by `SensitiveBulkOperationsOptions.MaxAuditedRows` (default `10_000`). If a single call would touch more subjects, it throws — narrow the predicate, process in batches, or raise the limit explicitly when you know the cost is acceptable.

### Blocking unaudited bulk operations

Register `SensitiveBulkOperationsGuardInterceptor` so that a direct `ExecuteUpdateAsync` / `ExecuteDeleteAsync` against an annotated entity fails fast instead of writing without an audit trail:

```csharp
builder.Services.AddSensitiveBulkOperations();

builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    options.UseSqlServer(connectionString);
    options.AddInterceptors(
        sp.GetRequiredService<SensitiveDataAuditInterceptor>(),
        sp.GetRequiredService<SensitiveBulkOperationsGuardInterceptor>());
});
```

Set `RequireExplicitAuditing = false` only when bulk operations on annotated entities are audited by a layer in front of EF Core.

### Concurrency considerations

Bulk operations perform a SELECT to prefetch affected `DataSubjectId` values, then execute the modification. Between the prefetch and the execution, concurrent transactions may insert, delete, or modify rows:

- If rows matching the query are **inserted** between prefetch and execution, they will be **modified but not audited**.
- If rows are **deleted** between prefetch and execution, audit records will be **created for subjects that no longer exist**.

For operations where audit completeness is critical, wrap both the prefetch and modification in an explicit transaction:

```csharp
using var txn = await db.Database.BeginTransactionAsync();
try
{
    var affected = await db.Customers
        .Where(c => c.Status == "Inactive")
        .ExecuteUpdateAuditedAsync(
            s => s.SetProperty(c => c.Email, "redacted@example.com"),
            auditStore,
            auditContext);
    
    await txn.CommitAsync();
}
catch
{
    await txn.RollbackAsync();
    throw;
}
```

Bulk operations are typically used in background jobs where concurrency is controlled, so this is usually not a concern. However, if bulk operations are executed in a web context with high concurrency, explicit transaction boundaries ensure audit correctness.

### Raw SQL is still your responsibility

`Database.ExecuteSqlRaw` and `ExecuteSqlInterpolated` are not intercepted: there is no LINQ expression to inspect and no safe way to project the affected subjects. Either avoid raw SQL against entities holding personal data, or emit audit records around it manually.

## NullAuditContext

`NullAuditContext` is a thread-safe singleton (`NullAuditContext.Instance`) that returns `null` for both `ActorId` and `IpAddressToken`. Use it in tests to keep audit records free of HTTP dependencies:

```csharp
var interceptor = new SensitiveDataAuditInterceptor(store, NullAuditContext.Instance);
```

---

## Advanced Features

### Snapshot Integrity with Content Hashing

`SensitiveFlow.Audit.Snapshots.EFCore` captures complete entity state at each mutation and verifies integrity using SHA256 hashing:

```csharp
var before = JsonSerializer.Serialize(originalCustomer);
var after = JsonSerializer.Serialize(updatedCustomer);

var snapshot = new ImmutableSnapshot
{
    DataSubjectId = customerId,
    AggregateId = customerId,
    BeforeJson = before,
    AfterJson = after,
};

snapshot.ComputeContentHash();  // SHA256(Before + After)
await snapshotStore.AppendAsync(snapshot);

// Later, verify the snapshot hasn't been modified
var stored = await snapshotStore.GetAsync(snapshot.Id);
if (!stored.VerifyContentHash())
{
    // Alert: audit record tampered with
}
```

**Performance**: <5ms for 1K records, 1.1s for 1M records (with automatic GZip compression).

### Bulk Operation Auditing at Scale

For high-volume updates on sensitive entities, use audited bulk helpers with automatic subject-level aggregation:

```csharp
var affected = await db.Customers
    .Where(c => c.Status == "Inactive")
    .ExecuteUpdateAuditedAsync(
        s => s
            .SetProperty(c => c.Email, "redacted@example.com")
            .SetProperty(c => c.Phone, "redacted"),
        auditStore,
        auditContext);

// Produces one AuditRecord per (DataSubjectId, field) pair
// Example: 1000 customers × 2 fields = 2000 audit records
```

**Cost guard**: `MaxAuditedRows` default 10,000 prevents runaway prefetch. Raise explicitly for large batch operations or split into multiple calls.

### Encryption Integration

Audit records can be transparently encrypted at the storage layer:

```csharp
services.AddEfCoreAuditStore<AuditDbContext>(options =>
{
    options.UseSqlServer(connectionString);
    options.EnableEncryption(encryption =>
    {
        encryption.Algorithm = EncryptionAlgorithm.AES256_GCM;
        encryption.KeyProvider = new LocalKeyProvider("32-byte-key");
    });
});
```

Encryption is applied on append, decryption on query. The algorithm and key version are stored, allowing transparent key rotation.

### Query Builder for Complex Audit Searches

Audit records accumulate at scale. Use the fluent query builder to filter without raw SQL:

```csharp
var records = await auditStore.QueryAsync(q =>
    q.ByDataSubject(customerId)
     .ByEntity("Order")
     .ByOperation(AuditOperation.Update, AuditOperation.Delete)
     .InDateRange(start: DateTime.UtcNow.AddDays(-30), end: DateTime.UtcNow)
     .OrderByTimestampDescending()
     .Skip(0)
     .Take(100)
);
```

Index requirements: composite index on `(DataSubjectId, Timestamp DESC)` for fast subject-scoped queries.

**Performance**: <12ms for single-criterion queries against 1M records; <8ms for complex filter chains.

### Real-Time Anomaly Detection

Detect suspicious patterns in the audit stream without manual polling:

```csharp
var policies = new[]
{
    new RealTimeAlertPolicy
    {
        Name = "BulkDelete",
        Pattern = AuditAnomalyPattern.DeleteCount,
        Threshold = 50,
        TimeWindow = TimeSpan.FromMinutes(5),
        Severity = AlertSeverity.Critical,
    },
    new RealTimeAlertPolicy
    {
        Name = "MultipleIps",
        Pattern = AuditAnomalyPattern.UniqueIpCount,
        Threshold = 3,
        TimeWindow = TimeSpan.FromMinutes(30),
        Severity = AlertSeverity.Warning,
    },
};

var anomalyDetector = new AuditAnomalyDetector(policies);
await anomalyDetector.ProcessAsync(newAuditRecords);
```

Built-in patterns: `BulkDelete`, `MultipleIps`, `UnusualHour`, `HighFrequencyAccess`.

**Performance**: <1ms overhead per audit record with 5-20 active policies.

### Compression for Historical Data

Archive older audit records using multi-algorithm compression:

```csharp
var archival = new AuditArchivalService();

// Compress records > 30 days old
var compressed = await archival.CompressAsync(
    records: oldRecords,
    algorithm: CompressionAlgorithm.Brotli
);

// Store in cold storage; decompress on-demand
var restored = await archival.DecompressAsync(compressed);
```

**Ratios**: GZip 65% (2.1ms/100KB), Deflate 62% (1.5ms), Brotli 72% (18ms).

---

**See [../BENCHMARK_SUMMARY.md](../BENCHMARK_SUMMARY.md) for performance baselines and capacity planning guidelines.**
