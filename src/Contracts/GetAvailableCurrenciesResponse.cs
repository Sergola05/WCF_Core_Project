using System.Collections.Generic;
using System.Runtime.Serialization;

namespace Contracts;

[DataContract]
public class GetAvailableCurrenciesResponse
{
    [DataMember]
    public List<string> CurrencyCodes { get; set; } = new();
}
