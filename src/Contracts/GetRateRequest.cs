using System;
using System.Runtime.Serialization;

namespace Contracts;

[DataContract]
public class GetRateRequest
{
    [DataMember]
    public string BaseCurrency { get; set; } = string.Empty;

    [DataMember]
    public string QuoteCurrency { get; set; } = string.Empty;

    [DataMember]
    public DateTime? Date { get; set; }
}
