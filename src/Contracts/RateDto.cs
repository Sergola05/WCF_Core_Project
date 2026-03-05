using System;
using System.Runtime.Serialization;

namespace Contracts;

[DataContract]
public class RateDto
{
    [DataMember]
    public string BaseCurrency { get; set; } = string.Empty;

    [DataMember]
    public string QuoteCurrency { get; set; } = string.Empty;

    [DataMember]
    public decimal Value { get; set; }

    [DataMember]
    public DateTime Timestamp { get; set; }

    [DataMember]
    public string SourceId { get; set; } = string.Empty;
}
