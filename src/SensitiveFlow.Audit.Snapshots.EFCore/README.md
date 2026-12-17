# SensitiveFlow.Audit.Snapshots.EFCore

Persists `AuditSnapshot` entries recording application-supplied before and after state for an aggregate. Query by aggregate or by data subject through `IAuditSnapshotStore`.

```csharp
using Microsoft.EntityFrameworkCore;
using SensitiveFlow.Audit.Snapshots.EFCore.Extensions;

builder.Services.AddEfCoreAuditSnapshotStore(options =>
    options.UseSqlite("Data Source=snapshots.db"));
```

The registration uses a dedicated `SnapshotDbContext`. Apply the [snapshot schema](../../tools/migrations/README.md), construct and redact the snapshot for the intended audience, and call `IAuditSnapshotStore.AppendAsync`. For an existing context with `AuditSnapshotEntity` mapped, register its context factory and use `AddEfCoreAuditSnapshotStore<TContext>()`.

See [aggregate snapshots](../../docs/audit.md#aggregate-snapshots--auditsnapshot) for an example.
