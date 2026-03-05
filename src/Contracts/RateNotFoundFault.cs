using System.Runtime.Serialization;

namespace Contracts;

[DataContract]
public class RateNotFoundFault
{
    [DataMember]
    public string BaseCurrency { get; set; } = string.Empty;

    [DataMember]
    public string QuoteCurrency { get; set; } = string.Empty;

    [DataMember]
    public string Message { get; set; } = string.Empty;
}
