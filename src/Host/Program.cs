using Application;
using CoreWCF;
using CoreWCF.Configuration;
using Host;
using Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using System;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddServiceModelServices();
builder.Services.AddServiceModelMetadata();

var cacheTtlMinutes = builder.Configuration.GetValue("RateCache:TtlMinutes", 10);
builder.Services.AddSingleton<RateAggregatorService>(sp =>
{
    var providers = sp.GetRequiredService<System.Collections.Generic.IEnumerable<IRateProvider>>();
    var cache = sp.GetRequiredService<IRateCache>();
    var logger = sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<RateAggregatorService>>();
    return new RateAggregatorService(providers, cache, logger, TimeSpan.FromMinutes(cacheTtlMinutes));
});

builder.Services.AddInfrastructure(options =>
{
    options.CbrBaseUrl = builder.Configuration["RateProviders:CbrBaseUrl"];
});

builder.Services.AddSingleton<ExchangeRateServiceImpl>();

var app = builder.Build();

app.UseServiceModel(builder =>
{
    builder.AddService<ExchangeRateServiceImpl>()
        .AddServiceEndpoint<ExchangeRateServiceImpl, Contracts.IExchangeRateService>(
            new BasicHttpBinding(),
            "/ExchangeRate.svc");
});

var serviceMetadataBehavior = app.Services.GetRequiredService<CoreWCF.Description.ServiceMetadataBehavior>();
serviceMetadataBehavior.HttpGetEnabled = true;

app.MapGet("/", () => "Currency Aggregator SOAP endpoint: /ExchangeRate.svc");

app.Run();
