using CoreWCF;

namespace Contracts;

[ServiceContract(Namespace = "http://currencyaggregator.example.com/")]
public interface IExchangeRateService
{
    [OperationContract]
    [FaultContract(typeof(ValidationFault))]
    [FaultContract(typeof(RateNotFoundFault))]
    GetRateResponse GetRate(GetRateRequest request);

    [OperationContract]
    [FaultContract(typeof(ValidationFault))]
    GetAvailableCurrenciesResponse GetAvailableCurrencies(GetAvailableCurrenciesRequest request);
}
