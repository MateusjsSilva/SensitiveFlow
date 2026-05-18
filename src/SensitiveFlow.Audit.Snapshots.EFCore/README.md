# SensitiveFlow.Audit.Snapshots.EFCore

Snapshot-based auditing that captures entity state before and after modifications.

## Main Components

### Audit Snapshots
- **`SnapshotAuditInterceptor`** — Captures full entity state
  - Before state (old values)
  - After state (new values)
  - Facilitates "what changed" analysis

## Features

- Full entity serialization (JSON)
- Diff generation between snapshots
- Useful for complex change tracking
- Higher storage overhead than field-level audit

## Usage

```csharp
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    options.AddInterceptors(
        sp.GetRequiredService<SnapshotAuditInterceptor>()
    );
});
```

## Advanced Features

### Delta Compression
- **`DeltaCompressionOptions`** & **`SnapshotDelta`** — Optimize storage by tracking only changes
  - Multiple compression algorithms (GZip, Deflate, Brotli)
  - Minimum size threshold for compression
  - Compression ratio tracking
  - Change counting and field deletion tracking

### JSON Patch Format
- **`JsonPatchOperation`** & **`JsonPatchDocument`** — RFC 6902 standard format
  - Supports all RFC 6902 operations (add, remove, replace, move, copy, test)
  - Factory methods for common operations
  - Operation validation
  - Compatible with standard JSON Patch clients

### Version Control
- **`SnapshotVersion`** & **`SnapshotBranch`** — Complete history with branching
  - Parent-child version relationships
  - Multiple branch support (main, feature branches)
  - Merge commit tracking
  - Branching point detection
  - Reversibility tracking
