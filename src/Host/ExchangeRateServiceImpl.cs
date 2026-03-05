using System;
using Application;
using Contracts;
using CoreWCF;
using Domain;
using Microsoft.Extensions.Logging;

namespace Host;

public class ExchangeRateServiceImpl : IExchangeRateService
{
    private readonly RateAggregatorService _aggregator;
    private readonly ILogger<ExchangeRateServiceImpl> _logger;

    public ExchangeRateServiceImpl(RateAggregatorService aggregator, ILogger<ExchangeRateServiceImpl> logger)
    {
        _aggregator = aggregator ?? throw new ArgumentNullException(nameof(aggregator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public GetRateResponse GetRate(GetRateRequest request)
    {
        if (request == null)
            throw new FaultException<ValidationFault>(new ValidationFault { Field = "request", Message = "Request is required." }, "Validation error");

        var baseCurrency = request.BaseCurrency?.Trim().ToUpperInvariant();
        var quoteCurrency = request.QuoteCurrency?.Trim().ToUpperInvariant();

        if (string.IsNullOrEmpty(baseCurrency))
            throw new FaultException<ValidationFault>(new ValidationFault { Field = "BaseCurrency", Message = "Base currency is required." }, "Validation error");
        if (string.IsNullOrEmpty(quoteCurrency))
            throw new FaultException<ValidationFault>(new ValidationFault { Field = "QuoteCurrency", Message = "Quote currency is required." }, "Validation error");

        var rate = _aggregator.GetRateAsync(baseCurrency, quoteCurrency, request.Date).GetAwaiter().GetResult();
        if (rate == null)
            throw new FaultException<RateNotFoundFault>(
                new RateNotFoundFault
                {
                    BaseCurrency = baseCurrency,
                    QuoteCurrency = quoteCurrency,
                    Message = $"Rate for {baseCurrency}/{quoteCurrency} was not found."
                },
                "Rate not found");

        _logger.LogInformation("GetRate {Base}/{Quote} = {Value} from {Source}", rate.BaseCurrency, rate.QuoteCurrency, rate.Value, rate.SourceId);

        return new GetRateResponse
        {
            Rate = ToRateDto(rate),
            SourceId = rate.SourceId,
            Timestamp = rate.Timestamp
        };
    }

    public GetAvailableCurrenciesResponse GetAvailableCurrencies(GetAvailableCurrenciesRequest request)
    {
        var list = _aggregator.GetAvailableCurrenciesAsync().GetAwaiter().GetResult();
        return new GetAvailableCurrenciesResponse { CurrencyCodes = new System.Collections.Generic.List<string>(list) };
    }

    private static RateDto ToRateDto(Rate rate) => new()
    {
        BaseCurrency = rate.BaseCurrency,
        QuoteCurrency = rate.QuoteCurrency,
        Value = rate.Value,
        Timestamp = rate.Timestamp,
        SourceId = rate.SourceId
    };
}
