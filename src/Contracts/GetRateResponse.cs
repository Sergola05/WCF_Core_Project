using System;
using System.Runtime.Serialization;

namespace Contracts;

[DataContract]
public class GetRateResponse
{
    [DataMember]
    public RateDto? Rate { get; set; }

    [DataMember]
    public string SourceId { get; set; } = string.Empty;

    [DataMember]
    public DateTime Timestamp { get; set; }
}
