using System;

namespace Domain;

public class Rate
{
    public string BaseCurrency { get; set; } = string.Empty;
    public string QuoteCurrency { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public DateTime Timestamp { get; set; }
    public string SourceId { get; set; } = string.Empty;
}
