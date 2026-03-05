using System.Runtime.Serialization;

namespace Contracts;

[DataContract]
public class ValidationFault
{
    [DataMember]
    public string Field { get; set; } = string.Empty;

    [DataMember]
    public string Message { get; set; } = string.Empty;
}
