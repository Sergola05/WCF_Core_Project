using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain;
using Microsoft.Extensions.Logging;

namespace Application;

public class RateAggregatorService
{
    private readonly IEnumerable<IRateProvider> _providers;
    private readonly IRateCache _cache;
    private readonly ILogger<RateAggregatorService> _logger;
    private readonly TimeSpan _cacheTtl;

    public RateAggregatorService(
        IEnumerable<IRateProvider> providers,
        IRateCache cache,
        ILogger<RateAggregatorService> logger,
        TimeSpan? cacheTtl = null)
    {
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheTtl = cacheTtl ?? TimeSpan.FromMinutes(10);
    }

    public async Task<Rate?> GetRateAsync(string baseCurrency, string quoteCurrency, DateTime? date, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(baseCurrency))
            throw new ArgumentException("Base currency is required.", nameof(baseCurrency));
        if (string.IsNullOrWhiteSpace(quoteCurrency))
            throw new ArgumentException("Quote currency is required.", nameof(quoteCurrency));

        var effectiveDate = date ?? DateTime.UtcNow.Date;
        var cacheKey = $"rate_{baseCurrency}_{quoteCurrency}_{effectiveDate:yyyyMMdd}";

        var cached = await _cache.GetAsync(cacheKey, cancellationToken).ConfigureAwait(false);
        if (cached != null)
        {
            _logger.LogDebug("Cache hit for {Key}", cacheKey);
            return cached;
        }

        foreach (var provider in _providers)
        {
            try
            {
                var rate = await provider.GetRateAsync(baseCurrency, quoteCurrency, effectiveDate, cancellationToken).ConfigureAwait(false);
                if (rate != null)
                {
                    await _cache.SetAsync(cacheKey, rate, _cacheTtl, cancellationToken).ConfigureAwait(false);
                    return rate;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Provider {SourceId} failed for {Base}/{Quote}, trying next.", provider.SourceId, baseCurrency, quoteCurrency);
            }
        }

        return null;
    }

    public async Task<IReadOnlyList<string>> GetAvailableCurrenciesAsync(CancellationToken cancellationToken = default)
    {
        var all = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var provider in _providers)
        {
            try
            {
                var list = await provider.GetAvailableCurrenciesAsync(cancellationToken).ConfigureAwait(false);
                if (list != null)
                    foreach (var c in list)
                        all.Add(c);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Provider {SourceId} failed for GetAvailableCurrencies.", provider.SourceId);
            }
        }
        return all.OrderBy(c => c).ToList();
    }
}
