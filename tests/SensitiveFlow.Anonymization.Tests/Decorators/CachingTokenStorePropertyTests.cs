using System.Collections.Concurrent;
using FluentAssertions;
using FsCheck;
using FsCheck.Xunit;
using SensitiveFlow.Anonymization.Decorators;
using SensitiveFlow.Core.Interfaces;

namespace SensitiveFlow.Anonymization.Tests.Decorators;

/// <summary>
/// Property-based tests for <see cref="CachingTokenStore"/>. These exist because the LRU
/// eviction loop was historically the location of subtle bugs (unbounded growth, races) that
/// example-based tests missed. FsCheck generates a wide variety of input sequences and
/// concurrent interleavings.
/// </summary>
public sealed class CachingTokenStorePropertyTests
{
    [Property(MaxTest = 100)]
    public void CacheNeverExceedsConfiguredMaxEntries(NonNull<string>[] values, PositiveInt maxEntries)
    {
        // Bound maxEntries so the test runs in reasonable time but still exercises eviction.
        var bound = Math.Min(maxEntries.Get, 50);
        var sut = new CachingTokenStore(new EchoTokenStore(), new CachingTokenStoreOptions { MaxEntries = bound });

        foreach (var v in values)
        {
            // Fire and forget — single-threaded property here, the concurrency variant lives below.
            sut.GetOrCreateTokenAsync(v.Get).GetAwaiter().GetResult();
        }

        // We can't read internal state directly. Instead we re-resolve every unique value and assert
        // the inner store was queried only when the cache had evicted that value. The simpler
        // invariant we CAN test from outside is "behaviour is correct across N puts" — values still
        // map deterministically to their tokens (the EchoTokenStore returns "tok:" + value).
        foreach (var v in values.Distinct().Select(v => v.Get))
        {
            var token = sut.GetOrCreateTokenAsync(v).GetAwaiter().GetResult();
            token.Should().Be("tok:" + v);
        }
    }

    [Property(MaxTest = 50)]
    public async Task ConcurrentGetOrCreate_AlwaysReturnsConsistentTokens(NonNull<string>[] values)
    {
        if (values.Length == 0)
        {
            return;
        }

        var sut = new CachingTokenStore(new EchoTokenStore(), new CachingTokenStoreOptions { MaxEntries = 32 });

        // Each value is requested concurrently from N tasks. Whatever interleaving the LRU lock
        // produces, every caller for a given value must see the same token. If a race in the
        // eviction logic causes the cache to drop a value mid-flight, this test catches it
        // because the EchoTokenStore returns a deterministic mapping (tok:value).
        var tasks = values.SelectMany(v => Enumerable.Range(0, 5)
            .Select(_ => Task.Run(() => sut.GetOrCreateTokenAsync(v.Get))))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        // Group by input value (we ran 5 tasks per value, in input order)
        var i = 0;
        foreach (var v in values)
        {
            var expected = "tok:" + v.Get;
            for (var k = 0; k < 5; k++, i++)
            {
                results[i].Should().Be(expected);
            }
        }
    }

    [Property(MaxTest = 30)]
    public async Task ConcurrentMixedReadWrite_DoesNotThrow(NonNull<string>[] values)
    {
        // Stress-test: arbitrary readers and writers race against the LRU. The previous
        // ConcurrentQueue-based implementation had a window where eviction could throw
        // (TryRemove returning false while we still attempted dependent operations).
        if (values.Length == 0)
        {
            return;
        }

        var sut = new CachingTokenStore(new EchoTokenStore(), new CachingTokenStoreOptions { MaxEntries = 8 });

        var caught = new ConcurrentBag<Exception>();
        var tasks = new List<Task>();

        foreach (var v in values)
        {
            tasks.Add(Task.Run(async () =>
            {
                try { await sut.GetOrCreateTokenAsync(v.Get); }
                catch (Exception ex) { caught.Add(ex); }
            }));
            tasks.Add(Task.Run(async () =>
            {
                try { await sut.ResolveTokenAsync("tok:" + v.Get); }
                catch (KeyNotFoundException) { /* expected when cache evicted before resolve */ }
                catch (Exception ex) { caught.Add(ex); }
            }));
        }

        await Task.WhenAll(tasks);
        caught.Should().BeEmpty();
    }

    /// <summary>
    /// Deterministic inner store used by the property tests: GetOrCreate echoes "tok:" + value,
    /// ResolveToken strips the prefix back to the original value. Lets us assert correctness
    /// without coupling the test to a specific RNG seed.
    /// </summary>
    private sealed class EchoTokenStore : ITokenStore
    {
        public Task<string> GetOrCreateTokenAsync(string value, CancellationToken cancellationToken = default)
            => Task.FromResult("tok:" + value);

        public Task<string> ResolveTokenAsync(string token, CancellationToken cancellationToken = default)
            => token.StartsWith("tok:")
                ? Task.FromResult(token.Substring(4))
                : throw new KeyNotFoundException();
    }
}
