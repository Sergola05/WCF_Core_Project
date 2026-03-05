using System;
using Application;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, Action<InfrastructureOptions>? configure = null)
    {
        var options = new InfrastructureOptions();
        configure?.Invoke(options);

        services.AddHttpClient();
        services.AddSingleton<IRateCache, InMemoryRateCache>();
        services.AddSingleton<IRateProvider>(sp =>
        {
            var factory = sp.GetRequiredService<IHttpClientFactory>();
            return new CbrRateProvider(factory, options.CbrBaseUrl);
        });
        services.AddSingleton<IRateProvider, MockRateProvider>();
        return services;
    }
}

public class InfrastructureOptions
{
    public string? CbrBaseUrl { get; set; }
}
