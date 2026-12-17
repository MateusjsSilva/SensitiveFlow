using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using SensitiveFlow.Core.Interfaces;

namespace SensitiveFlow.TokenStore.Redis;

/// <summary>
/// Distributed token store backed by Redis for high-throughput pseudonymization.
/// </summary>
/// <remarks>
/// <para>
/// This implementation uses Redis as a distributed cache for token mappings, enabling
/// horizontal scaling across multiple application instances. Token-to-value mappings are
/// stored with optional TTL for automatic expiration.
/// </para>
/// <para>
/// <b>Important:</b> Redis is not a durable store by default. For production use with
/// retention requirements, configure Redis persistence (RDB snapshots or AOF).
/// </para>
/// <para>
/// <b>Usage:</b>
/// <code>
/// var redis = ConnectionMultiplexer.Connect("localhost:6379");
/// var tokenStore = new RedisTokenStore(redis, keyPrefix: "app:tokens:");
/// var token = await tokenStore.GetOrCreateTokenAsync("alice@example.com");
/// </code>
/// </para>
/// </remarks>
public sealed class RedisTokenStore : ITokenStore, IHealthProbe
{
    private readonly IConnectionMultiplexer _redis;
    private readonly string _keyPrefix;
    private readonly string _reverseKeyPrefix;
    private readonly TimeSpan? _defaultExpiry;

    /// <summary>
    /// Initializes a new instance of <see cref="RedisTokenStore"/>.
    /// </summary>
    /// <param name="redis">Connected Redis client.</param>
    /// <param name="keyPrefix">Prefix for forward mappings (token → value). Defaults to "tokens:".</param>
    /// <param name="defaultExpiry">Optional TTL for keys. If <c>null</c>, keys never expire (careful with memory!).</param>
    public RedisTokenStore(
        IConnectionMultiplexer redis,
        string keyPrefix = "tokens:",
        TimeSpan? defaultExpiry = null)
    {
        _redis = redis ?? throw new ArgumentNullException(nameof(redis));
        _keyPrefix = keyPrefix ?? throw new ArgumentNullException(nameof(keyPrefix));
        _reverseKeyPrefix = keyPrefix + "rev:";
        _defaultExpiry = defaultExpiry;
    }

    /// <inheritdoc />
    public async Task ProbeAsync(CancellationToken cancellationToken = default)
        => await _redis.GetDatabase().PingAsync().WaitAsync(cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    /// <remarks>
    /// StackExchange.Redis does not accept <see cref="CancellationToken"/> on its async APIs
    /// (the operations are fire-and-await), so cancellation is observed via
    /// <see cref="Task.WaitAsync(CancellationToken)"/>. The Redis command will still execute
    /// to completion server-side; only the local wait is cancelled.
    /// </remarks>
    public async Task<string> GetOrCreateTokenAsync(string value, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);

        var db = _redis.GetDatabase();
        var reverseKey = _reverseKeyPrefix + value;

        // Check if token already exists
        var existingToken = await db.StringGetAsync(reverseKey).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (existingToken.HasValue && !existingToken.IsNull)
        {
            // Refresh TTL if configured
            if (_defaultExpiry.HasValue)
            {
                await db.KeyExpireAsync(reverseKey, _defaultExpiry).WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            return existingToken.ToString();
        }

        // Generate new token
        var token = GenerateToken();
        var tokenKey = _keyPrefix + token;

        // Store bidirectional mapping
        var transaction = db.CreateTransaction();
        _ = transaction.StringSetAsync(tokenKey, value, _defaultExpiry);
        _ = transaction.StringSetAsync(reverseKey, token, _defaultExpiry);

        var success = await transaction.ExecuteAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
        if (!success)
        {
            // Do NOT include the value or token in the exception text — exceptions are commonly
            // captured by APM (Sentry, Application Insights, etc.) and the value is PII while
            // the token is the pseudonymization key. Either leak is a serious privacy regression.
            throw new InvalidOperationException(
                "Failed to store token mapping in Redis. The Redis transaction returned failure.");
        }

        return token;
    }

    /// <inheritdoc />
    public async Task<string> ResolveTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);

        var db = _redis.GetDatabase();
        var tokenKey = _keyPrefix + token;

        var value = await db.StringGetAsync(tokenKey).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (!value.HasValue || value.IsNull)
        {
            // Do NOT include the token in the exception message — APM/logs commonly capture
            // exception text and the token is the pseudonymization key.
            throw new KeyNotFoundException(
                "Token not found in Redis token store. It may have expired or never existed.");
        }

        return value.ToString();
    }

    /// <summary>
    /// Deletes a token mapping from Redis (for manual cleanup or right-to-erasure).
    /// </summary>
    /// <param name="token">The token to delete.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<bool> DeleteTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);

        var db = _redis.GetDatabase();
        var tokenKey = _keyPrefix + token;

        // First, resolve the value to delete the reverse mapping
        var value = await db.StringGetAsync(tokenKey).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (!value.HasValue || value.IsNull)
        {
            return false;
        }

        var reverseKey = _reverseKeyPrefix + value.ToString();

        // Delete both forward and reverse mappings
        var transaction = db.CreateTransaction();
        _ = transaction.KeyDeleteAsync(tokenKey);
        _ = transaction.KeyDeleteAsync(reverseKey);

        return await transaction.ExecuteAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Retrieves health information about the Redis connection.
    /// </summary>
    /// <param name="logger">Optional logger; when provided, the underlying failure is recorded.</param>
    /// <returns><c>true</c> if Redis is reachable and responding; <c>false</c> otherwise.</returns>
    public async Task<bool> IsHealthyAsync(ILogger? logger = null)
    {
        try
        {
            var db = _redis.GetDatabase();
            var pong = await db.ExecuteAsync("ping").ConfigureAwait(false);
            return pong?.ToString()?.Equals("PONG", StringComparison.OrdinalIgnoreCase) ?? false;
        }
        catch (Exception ex)
        {
            // Log so operators can diagnose connectivity issues. Swallowing silently was
            // the original behaviour but made remote Redis outages invisible.
            logger?.LogWarning(ex, "Redis token store health check failed: {Message}", ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Returns the count of stored tokens in Redis (approximate for large datasets).
    /// </summary>
    public async Task<long> GetTokenCountAsync()
    {
        var server = _redis.GetServer(_redis.GetEndPoints().First());
        var keys = server.KeysAsync(pattern: _keyPrefix + "*");
        var count = 0L;
        await foreach (var _ in keys)
        {
            count++;
        }
        return count;
    }

    private static string GenerateToken()
    {
        // Generate a URL-safe base64 token
        var bytes = new byte[16];
        using var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        var token = Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
        return "tok_" + token;
    }
}
