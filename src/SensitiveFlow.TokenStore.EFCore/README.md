# SensitiveFlow.TokenStore.EFCore

Persists reversible pseudonym mappings in an EF Core database. The store generates a random token and looks up the original by token. The mapping table contains the original values. Control access to the database and configure encryption at rest where required.

## Setup

```csharp
using Microsoft.EntityFrameworkCore;
using SensitiveFlow.TokenStore.EFCore.Extensions;

builder.Services.AddEfCoreTokenStore(options =>
    options.UseSqlite("Data Source=tokens.db"));
```

This registers the token store with a dedicated `TokenDbContext`. Apply the [token schema](../../tools/migrations/README.md) before use. With an existing EF Core context that maps `TokenMappingEntity`, register its context factory and call `AddEfCoreTokenStore<TContext>()`.

The `IHealthProbe` implementation checks that the token mapping table can be queried without creating mappings.

## Advanced Features

### Token Expiration
Use the expiration service to inspect or purge mappings that have an expiry date.

```csharp
var expirationService = new TokenExpirationService<TokenDbContext>(factory);
var expiredCount = await expirationService.GetExpiredCountAsync();
await expirationService.PurgeExpiredAsync();
```

**Components:**
- `TokenExpirationOptions` — Configures TTL and purge behavior
- `TokenExpirationService<TContext>` — Manages expiration and cleanup
- `TokenMappingEntity.ExpiresAt` — Optional expiration timestamp

### Salting Strategies
Use contextual salts to ensure the same value produces different tokens in different contexts:

```csharp
var plainStrategy = new PlainTextSaltStrategy();
var plainSalted = plainStrategy.Apply("alice@example.com", null);  // "alice@example.com"

var prefixStrategy = new PrefixSaltStrategy();
var emailSalted = prefixStrategy.Apply("alice@example.com", "email");    // "email:alice@example.com"
var phoneSalted = prefixStrategy.Apply("alice@example.com", "phone");    // "phone:alice@example.com"

var registry = new TokenSaltStrategyRegistry();
registry.Register("custom", new PrefixSaltStrategy());
var strategy = registry.GetOrDefault("custom");
```

**Components:**
- `ITokenSaltStrategy` — Strategy interface
- `PlainTextSaltStrategy` — No-op default
- `PrefixSaltStrategy` — Contextual prefix salt
- `TokenSaltStrategyRegistry` — Named strategy registry

### Key Rotation
Seamlessly migrate tokens when the pseudonymization scheme changes:

```csharp
var rotationService = new TokenKeyRotationService<TokenDbContext>(factory);

var allTokens = await rotationService.GetAllTokensAsync();

await rotationService.ReplaceTokenAsync(mappingId, "new-token");

var updates = new[] { (id1, "token1"), (id2, "token2") };
await rotationService.BulkReplaceAsync(updates);

await rotationService.DeleteAsync(mappingId);
```

**Components:**
- `TokenKeyRotationService<TContext>` — Bulk token migration
  - `GetAllTokensAsync()` — Inspect all mappings
  - `ReplaceTokenAsync()` — Update single mapping
  - `BulkReplaceAsync()` — Batch update
  - `DeleteAsync()` — Remove mapping

### Audit of Pseudonymization
Track token operations without storing original values:

```csharp
var auditSink = new InMemoryTokenAuditSink();
var innerStore = new EfCoreTokenStore<TokenDbContext>(factory);

var auditingStore = new AuditingTokenStore(innerStore, auditSink, actorId: "user-123");

var token = await auditingStore.GetOrCreateTokenAsync("alice@example.com");
await auditingStore.ResolveTokenAsync(token);

var records = auditSink.GetRecords();
// records[0]: { Token = "token-...", Operation = Created, OccurredAt = ..., ActorId = "user-123" }
// records[1]: { Token = "token-...", Operation = Resolved, OccurredAt = ..., ActorId = "user-123" }
```

**Components:**
- `TokenAuditOperation` — Enum: `Created`, `Resolved`, `Expired`
- `TokenAuditRecord` — Immutable audit event
- `ITokenAuditSink` — Audit recipient interface
- `InMemoryTokenAuditSink` — Thread-safe in-memory sink (testing/development)
- `AuditingTokenStore` — Decorator that wraps `ITokenStore` and records operations
