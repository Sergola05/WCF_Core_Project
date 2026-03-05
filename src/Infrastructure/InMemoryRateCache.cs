using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Application;
using Domain;

namespace Infrastructure;

public class InMemoryRateCache : IRateCache
{
    private readonly ConcurrentDictionary<string, CachedEntry> _store = new();

    public Task<Rate?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        if (_store.TryGetValue(key, out var entry) && entry.ExpiresAt > DateTime.UtcNow)
            return Task.FromResult<Rate?>(entry.Rate);
        return Task.FromResult<Rate?>(null);
    }

    public Task SetAsync(string key, Rate rate, TimeSpan absoluteTtl, CancellationToken cancellationToken = default)
    {
        _store[key] = new CachedEntry(rate, DateTime.UtcNow.Add(absoluteTtl));
        return Task.CompletedTask;
    }

    private sealed class CachedEntry
    {
        public Rate Rate { get; }
        public DateTime ExpiresAt { get; }
        public CachedEntry(Rate rate, DateTime expiresAt) { Rate = rate; ExpiresAt = expiresAt; }
    }
}
