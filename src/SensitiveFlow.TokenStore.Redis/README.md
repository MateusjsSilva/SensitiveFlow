# SensitiveFlow.TokenStore.Redis

Registers a Redis-backed `ITokenStore` for reversible pseudonymization. Pass a connection string or an existing StackExchange.Redis multiplexer.

```csharp
using SensitiveFlow.Anonymization.Extensions;
using SensitiveFlow.TokenStore.Redis;

builder.Services.AddRedisTokenStore(redisConnectionString, keyPrefix: "myapp:tokens:");
builder.Services.AddTokenPseudonymizer();
```

An optional `defaultExpiry` sets a TTL for mappings. Expired or lost mappings prevent resolving the original values. Configure Redis persistence and access controls when mappings must survive a restart. The health probe checks Redis reachability with a ping.

See [Redis Microservice Sample](../../samples/Redis.Microservice.Sample/README.md) for a distributed example.
