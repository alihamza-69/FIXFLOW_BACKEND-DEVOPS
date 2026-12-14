using System.Collections.Concurrent;
using FixFlow.Application.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace FixFlow.Infrastructure.Caching;

/// <summary>
/// Thread-safe IMemoryCache wrapper supporting explicit key and prefix-based invalidation.
/// Used for frequently read, slowly changing data (Categories) and aggregated dashboard metrics.
/// </summary>
public sealed class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<string, byte> _keys = new();

    public MemoryCacheService(IMemoryCache cache) => _cache = cache;

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        TimeSpan ttl,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken ct = default)
    {
        if (_cache.TryGetValue(key, out T? existing) && existing is not null)
        {
            return existing;
        }

        var value = await factory(ct);
        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = ttl
        };
        options.RegisterPostEvictionCallback((evictedKey, _, _, _) =>
        {
            if (evictedKey is string k) _keys.TryRemove(k, out _);
        });

        _cache.Set(key, value, options);
        _keys.TryAdd(key, 0);
        return value;
    }

    public void Remove(string key)
    {
        _cache.Remove(key);
        _keys.TryRemove(key, out _);
    }

    public void RemoveByPrefix(string prefix)
    {
        foreach (var key in _keys.Keys)
        {
            if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                Remove(key);
            }
        }
    }
}
