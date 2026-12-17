# SensitiveFlow.Audit.EFCore.Outbox

Queues audit records for asynchronous delivery through one or more `IAuditOutboxPublisher` implementations. The hosted `AuditOutboxDispatcher` polls for pending entries and handles retries and dead letters.

```csharp
using Microsoft.EntityFrameworkCore;
using SensitiveFlow.Audit.EFCore.Extensions;
using SensitiveFlow.Audit.EFCore.Outbox.Extensions;
using SensitiveFlow.Core.Interfaces;

builder.Services.AddEfCoreAuditStore(options => options.UseSqlite("Data Source=audit.db"));
builder.Services.AddEfCoreAuditOutbox();
builder.Services.AddScoped<IAuditOutboxPublisher, MyAuditPublisher>();
```

Apply the [audit and outbox schemas](../../tools/migrations/README.md) before starting the dispatcher. Register the outbox directly after the dedicated EF Core audit store and before retry or diagnostics decorators. With that registration, the audit row and its outbox entry share one `AuditDbContext.SaveChangesAsync` call and the provider's transaction. An application write in a separate context has its own transaction.

With an incompatible audit store, the writes run sequentially. An enqueue failure can leave an audit record that needs reconciliation. Publishers should handle repeat deliveries using the audit record identifier.

See the [outbox example](../../docs/outbox-example.md) for dispatcher and publisher configuration.
