using System.Collections.Concurrent;
using SensitiveFlow.Core.Interfaces;

namespace SensitiveFlow.Anonymization.Decorators;

/// <summary>
/// Caches token mappings in front of a durable <see cref="ITokenStore"/> to reduce repeated store roundtrips.
/// </summary>
/// <remarks>
/// The cache is in-process and bounded by an approximate entry count. It stores original values in memory,
/// so applications with stricter memory exposure requirements should use a distributed or encrypted cache
/// in a custom decorator instead.
/// </remarks>
public sealed class CachingTokenStore : ITokenStore, IHealthProbe
{
    private readonly ITokenStore _inner;
    private readonly CachingTokenStoreOptions _options;
    // Lookup dictionaries are concurrent for lock-free reads on the hot path.
    private readonly ConcurrentDictionary<string, string> _valueToToken = new();
    private readonly ConcurrentDictionary<string, string> _tokenToValue = new();
    // Insertion-order tracking + eviction live under a lock. A LinkedList gives O(1) eviction at
    // the head; the dictionary _entryNodes ensures a value is recorded at most once (preventing
    // the unbounded growth the previous ConcurrentQueue-based implementation suffered).
    private readonly object _orderLock = new();
    private readonly LinkedList<string> _order = new();
    private readonly Dictionary<string, LinkedListNode<string>> _entryNodes = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of <see cref="CachingTokenStore"/>.</summary>
    public CachingTokenStore(ITokenStore inner, CachingTokenStoreOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(inner);

        _inner = inner;
        _options = options ?? new CachingTokenStoreOptions();

        if (_options.MaxEntries <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Maximum cache entries must be greater than zero.");
        }
    }

    /// <inheritdoc />
    public bool CanProbe => _inner is IHealthProbe { CanProbe: true };

    /// <inheritdoc />
    public Task ProbeAsync(CancellationToken cancellationToken = default)
        => _inner is IHealthProbe { CanProbe: true } probe
            ? probe.ProbeAsync(cancellationToken)
            : throw new NotSupportedException("The underlying token store does not support health probes.");

    /// <inheritdoc />
    public async Task<string> GetOrCreateTokenAsync(string value, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (_valueToToken.TryGetValue(value, out var cachedToken))
        {
            return cachedToken;
        }

        var token = await _inner.GetOrCreateTokenAsync(value, cancellationToken).ConfigureAwait(false);
        Remember(value, token);
        return token;
    }

    /// <inheritdoc />
    public async Task<string> ResolveTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(token);

        if (_tokenToValue.TryGetValue(token, out var cachedValue))
        {
            return cachedValue;
        }

        var value = await _inner.ResolveTokenAsync(token, cancellationToken).ConfigureAwait(false);
        Remember(value, token);
        return value;
    }

    private void Remember(string value, string token)
    {
        _valueToToken[value] = token;
        _tokenToValue[token] = value;

        // Lock around both the order-tracking dictionary and the eviction loop so multiple
        // concurrent writers can't (a) record the same value twice, or (b) evict an entry
        // that was just inserted by a sibling thread.
        lock (_orderLock)
        {
            // Move-to-back if already present, otherwise add. Either way, this value becomes
            // the most-recently-used; the LRU eviction at the front always evicts something else.
            if (_entryNodes.TryGetValue(value, out var existingNode))
            {
                _order.Remove(existingNode);
                _order.AddLast(existingNode);
            }
            else
            {
                var node = _order.AddLast(value);
                _entryNodes[value] = node;
            }

            while (_entryNodes.Count > _options.MaxEntries)
            {
                var firstNode = _order.First;
                if (firstNode is null)
                {
                    break;
                }

                var oldValue = firstNode.Value;
                _order.RemoveFirst();
                _entryNodes.Remove(oldValue);

                if (_valueToToken.TryRemove(oldValue, out var oldToken))
                {
                    _tokenToValue.TryRemove(oldToken, out _);
                }
            }
        }
    }
}

/// <summary>Options controlling <see cref="CachingTokenStore"/> cache size.</summary>
public sealed class CachingTokenStoreOptions
{
    /// <summary>Approximate maximum number of token mappings kept in memory. Default <c>1024</c>.</summary>
    public int MaxEntries { get; set; } = 1024;
}
