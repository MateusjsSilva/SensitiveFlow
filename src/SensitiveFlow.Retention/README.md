# SensitiveFlow.Retention

Evaluates expiration policies declared with `[RetentionData]`. `RetentionEvaluator` reports expiration to registered handlers. `RetentionExecutor` applies configured actions such as in-place anonymization, and can run in dry-run mode.

```csharp
using SensitiveFlow.Retention.Extensions;

builder.Services.AddRetention();
builder.Services.AddRetentionExecutor();
```

For periodic processing, register `AddRetentionScheduler<AppDbContext>(options => options.Interval = TimeSpan.FromHours(1))` after registering the application's EF Core context. The hosted service uses `RetentionSchedulerOptions` for the interval, initial delay, batch size, and error handling.

See the [retention guide](../../docs/retention.md) for policies, application handlers, and execution examples.
