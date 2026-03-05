using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application;
using Domain;

namespace Infrastructure;

public class CbrRateProvider : IRateProvider
{
    public string SourceId => "CBR";
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly string _baseUrl;

    public CbrRateProvider(IHttpClientFactory httpClientFactory, string? baseUrl = null)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _baseUrl = baseUrl ?? "https://www.cbr-xml-daily.ru";
    }

    public async Task<Rate?> GetRateAsync(string baseCurrency, string quoteCurrency, DateTime? date, CancellationToken cancellationToken = default)
    {
        var url = date == null
            ? $"{_baseUrl}/daily_json.js"
            : $"{_baseUrl}/archive/{date.Value:yyyy/MM/dd}/daily_json.js";
        var client = _httpClientFactory.CreateClient();
        var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("Valute", out var valute))
            return null;

        var basePerRub = GetRateToRub(valute, baseCurrency);
        var quotePerRub = GetRateToRub(valute, quoteCurrency);
        if (basePerRub == null || quotePerRub == null)
            return null;
        var value = basePerRub.Value / quotePerRub.Value;
        var timestamp = DateTime.UtcNow;
        if (doc.RootElement.TryGetProperty("Date", out var d) && d.GetString() is { } dateStr &&
            DateTime.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            timestamp = parsed;

        return new Rate
        {
            BaseCurrency = baseCurrency,
            QuoteCurrency = quoteCurrency,
            Value = value,
            Timestamp = timestamp,
            SourceId = SourceId
        };
    }

    public async Task<IReadOnlyList<string>> GetAvailableCurrenciesAsync(CancellationToken cancellationToken = default)
    {
        var list = new List<string> { "RUB" };
        var url = $"{_baseUrl}/daily_json.js";
        var client = _httpClientFactory.CreateClient();
        try
        {
            var response = await client.GetAsync(url, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("Valute", out var valute))
                foreach (var prop in valute.EnumerateObject())
                    list.Add(prop.Name);
        }
        catch
        {
            list.AddRange(new[] { "USD", "EUR", "GBP" });
        }
        return list;
    }

    private static decimal? GetRateToRub(JsonElement valute, string code)
    {
        if (string.Equals(code, "RUB", StringComparison.OrdinalIgnoreCase))
            return 1m;
        if (!valute.TryGetProperty(code, out var cur))
            return null;
        if (!cur.TryGetProperty("Value", out var valueEl) || !cur.TryGetProperty("Nominal", out var nominalEl))
            return null;
        var nominal = nominalEl.GetDecimal();
        var value = valueEl.GetDecimal();
        return nominal > 0 ? value / nominal : value;
    }
}
