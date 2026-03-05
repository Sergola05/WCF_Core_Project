using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application;
using Domain;

namespace Infrastructure;

public class MockRateProvider : IRateProvider
{
    public string SourceId => "Mock";

    private static readonly Dictionary<string, decimal> Rates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["USD"] = 95.0m,
        ["EUR"] = 102.0m,
        ["GBP"] = 120.0m,
        ["RUB"] = 1.0m
    };

    public Task<Rate?> GetRateAsync(string baseCurrency, string quoteCurrency, DateTime? date, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (baseRate, quoteRate) = (GetRate(baseCurrency), GetRate(quoteCurrency));
        if (baseRate == null || quoteRate == null)
            return Task.FromResult<Rate?>(null);
        var value = quoteRate.Value / baseRate.Value;
        return Task.FromResult<Rate?>(new Rate
        {
            BaseCurrency = baseCurrency,
            QuoteCurrency = quoteCurrency,
            Value = value,
            Timestamp = DateTime.UtcNow,
            SourceId = SourceId
        });
    }

    public Task<IReadOnlyList<string>> GetAvailableCurrenciesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<string>>(new List<string>(Rates.Keys));
    }

    private static decimal? GetRate(string code) => Rates.TryGetValue(code, out var r) ? r : null;
}
