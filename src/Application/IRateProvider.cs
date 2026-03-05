using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Domain;

namespace Application;

public interface IRateProvider
{
    string SourceId { get; }

    Task<Rate?> GetRateAsync(string baseCurrency, string quoteCurrency, DateTime? date, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetAvailableCurrenciesAsync(CancellationToken cancellationToken = default);
}
