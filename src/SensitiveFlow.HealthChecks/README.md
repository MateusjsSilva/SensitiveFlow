# SensitiveFlow.HealthChecks

Health checks and helper services for verifying SensitiveFlow runtime wiring.

## What this package currently provides

### Built-in health checks

- `AuditStoreHealthCheck`
- `TokenStoreHealthCheck`
- `AuditOutboxHealthCheck`

### Helper services

- `RetentionPolicyValidator`
- `HealthCheckPerformanceCollector`
- `DataQualityChecker`
- `HealthAlertingPolicy`
- `AuditAgeTracker`

## Registration

### Core health checks

```csharp
builder.Services.AddSingleton<IAuditStore, MyAuditStore>();
builder.Services.AddSingleton<ITokenStore, MyTokenStore>();

builder.Services.AddSensitiveFlowHealthChecks()
    .AddAuditStoreCheck()
    .AddTokenStoreCheck()
    .AddAuditOutboxCheck();
```

### Optional helper services

```csharp
builder.Services.AddSensitiveFlowHealthCheckEnhancements(options =>
{
    options.ConfigureAlerting(policy =>
    {
        // configure rules
    });

    options.ConfigureAuditAgeTracking(tracker =>
    {
        tracker.WarningDaysThreshold = 30;
        tracker.CriticalDaysThreshold = 90;
    });
});
```

## Behavior

### `AuditStoreHealthCheck`

- Uses `IHealthProbe` when the store implements it.
- Otherwise falls back to `QueryAsync(take: 1)`.
- Returns `Healthy` when the probe/read succeeds.
- Returns `Unhealthy` when the probe/read throws.

### `TokenStoreHealthCheck`

- Requires the token store to implement `IHealthProbe` for active verification.
- Returns `Healthy` when `ProbeAsync` succeeds.
- Returns `Degraded` when the store does not implement `IHealthProbe`, because the package cannot safely verify durability or connectivity through `ITokenStore` alone.
- Returns `Unhealthy` when `ProbeAsync` throws.

### `AuditOutboxHealthCheck`

- Returns `Healthy` for durable or development-only outboxes.
- Returns `Degraded` when a non-durable outbox is configured outside Development.

## Notes

- `TokenStoreHealthCheck` is intentionally conservative. `ITokenStore` exposes no safe, side-effect-free read probe, so reporting `Healthy` without `IHealthProbe` would be a false positive.
- `AuditStoreHealthCheck` uses a minimal read fallback because `IAuditStore` already exposes query APIs.
- `AuditAgeTracker` uses `DateTime.UtcNow` directly today, which is fine for production use but less ideal for deterministic tests.

## Example endpoint

```csharp
app.MapHealthChecks("/health");
```
