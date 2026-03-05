using System;
using System.Threading;
using System.Threading.Tasks;
using Domain;

namespace Application;

public interface IRateCache
{
    Task<Rate?> GetAsync(string key, CancellationToken cancellationToken = default);

    Task SetAsync(string key, Rate rate, TimeSpan absoluteTtl, CancellationToken cancellationToken = default);
}
