# WCF_Core_Project — Агрегатор курсов валют

Учебный проект на CoreWCF: SOAP-сервис агрегирует курсы валют из нескольких источников (API ЦБ РФ и mock), кеширует их и отдаёт по контракту GetRate / GetAvailableCurrencies.

---

## Структура решения

```
WCF_Core_Project/
  WCF_Core_Project.slnx       — единственный файл решения
  src/
    Contracts/                — контракты SOAP (DTO, Fault, ServiceContract)
    Domain/                   — доменные модели (Rate, CurrencyPair, SourceInfo)
    Application/              — порты (IRateProvider, IRateCache) и RateAggregatorService
    Infrastructure/           — провайдеры (CBR, Mock) и InMemoryRateCache
    Host/                     — ASP.NET Core + CoreWCF, эндпоинт /ExchangeRate.svc
  tests/
    Tests/                    — xUnit-тесты RateAggregatorService
```

---

## 1. Контракты (Contracts)

Сервис описывается интерфейсом с атрибутами CoreWCF и отдельными Request/Response DTO.

**Сервисный контракт** — `IExchangeRateService.cs`:

```csharp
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
```

**Пример Request DTO** — `GetRateRequest.cs`:

```csharp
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
```

**Тип курса в ответе** — `RateDto.cs`:

```csharp
[DataContract]
public class RateDto
{
    [DataMember] public string BaseCurrency { get; set; } = string.Empty;
    [DataMember] public string QuoteCurrency { get; set; } = string.Empty;
    [DataMember] public decimal Value { get; set; }
    [DataMember] public DateTime Timestamp { get; set; }
    [DataMember] public string SourceId { get; set; } = string.Empty;
}
```

Для ошибок используются Fault-контракты: `ValidationFault` (поле + сообщение), `RateNotFoundFault` (пара валют + сообщение).

---

## 2. Домен (Domain)

Модель курса без зависимостей от контрактов и инфраструктуры:

```csharp
namespace Domain;

public class Rate
{
    public string BaseCurrency { get; set; } = string.Empty;
    public string QuoteCurrency { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public DateTime Timestamp { get; set; }
    public string SourceId { get; set; } = string.Empty;
}
```

Дополнительно в Domain есть `CurrencyPair` и `SourceInfo`.

---

## 3. Application — порты и сервис агрегации

**Порт провайдера курсов** — `IRateProvider.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Domain;

namespace Application;

public interface IRateProvider
{
    string SourceId { get; }

    Task<Rate?> GetRateAsync(string baseCurrency, string quoteCurrency, DateTime? date, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetAvailableCurrenciesAsync(CancellationToken cancellationToken = default);
}
```

**Сервис агрегации** реализует паттерн Cache-Aside: сначала кеш, при промахе — перебор провайдеров по порядку, при успехе — запись в кеш. Фрагмент `RateAggregatorService.cs`:

```csharp
public async Task<Rate?> GetRateAsync(string baseCurrency, string quoteCurrency, DateTime? date, CancellationToken cancellationToken = default)
{
    var effectiveDate = date ?? DateTime.UtcNow.Date;
    var cacheKey = $"rate_{baseCurrency}_{quoteCurrency}_{effectiveDate:yyyyMMdd}";

    var cached = await _cache.GetAsync(cacheKey, cancellationToken).ConfigureAwait(false);
    if (cached != null)
    {
        _logger.LogDebug("Cache hit for {Key}", cacheKey);
        return cached;
    }

    foreach (var provider in _providers)
    {
        try
        {
            var rate = await provider.GetRateAsync(baseCurrency, quoteCurrency, effectiveDate, cancellationToken).ConfigureAwait(false);
            if (rate != null)
            {
                await _cache.SetAsync(cacheKey, rate, _cacheTtl, cancellationToken).ConfigureAwait(false);
                return rate;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Provider {SourceId} failed for {Base}/{Quote}, trying next.", provider.SourceId, baseCurrency, quoteCurrency);
        }
    }
    return null;
}
```

---

## 4. Infrastructure — кеш и провайдеры

**Кеш в памяти с TTL** — `InMemoryRateCache.cs`:

```csharp
public class InMemoryRateCache : IRateCache
{
    private readonly ConcurrentDictionary<string, CachedEntry> _store = new();

    public Task<Rate?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        if (_store.TryGetValue(key, out var entry) && entry.ExpiresAt > DateTime.UtcNow)
            return Task.FromResult<Rate?>(entry.Rate);
        return Task.FromResult<Rate?>(null);
    }

    public Task SetAsync(string key, Rate rate, TimeSpan absoluteTtl, CancellationToken cancellationToken = default)
    {
        _store[key] = new CachedEntry(rate, DateTime.UtcNow.Add(absoluteTtl));
        return Task.CompletedTask;
    }

    private sealed class CachedEntry
    {
        public Rate Rate { get; }
        public DateTime ExpiresAt { get; }
        public CachedEntry(Rate rate, DateTime expiresAt) { Rate = rate; ExpiresAt = expiresAt; }
    }
}
```

**Регистрация в DI** — `ServiceCollectionExtensions.cs`:

```csharp
public static IServiceCollection AddInfrastructure(this IServiceCollection services, Action<InfrastructureOptions>? configure = null)
{
    var options = new InfrastructureOptions();
    configure?.Invoke(options);

    services.AddHttpClient();
    services.AddSingleton<IRateCache, InMemoryRateCache>();
    services.AddSingleton<IRateProvider>(sp =>
    {
        var factory = sp.GetRequiredService<IHttpClientFactory>();
        return new CbrRateProvider(factory, options.CbrBaseUrl);
    });
    services.AddSingleton<IRateProvider, MockRateProvider>();
    return services;
}
```

Порядок провайдеров: сначала CBR (реальный API), затем Mock (fallback).

---

## 5. Host — CoreWCF и DI

**Настройка сервиса и эндпоинта** — фрагмент `Program.cs`:

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddServiceModelServices();
builder.Services.AddServiceModelMetadata();

var cacheTtlMinutes = builder.Configuration.GetValue("RateCache:TtlMinutes", 10);
builder.Services.AddSingleton<RateAggregatorService>(sp =>
{
    var providers = sp.GetRequiredService<System.Collections.Generic.IEnumerable<IRateProvider>>();
    var cache = sp.GetRequiredService<IRateCache>();
    var logger = sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<RateAggregatorService>>();
    return new RateAggregatorService(providers, cache, logger, TimeSpan.FromMinutes(cacheTtlMinutes));
});

builder.Services.AddInfrastructure(options =>
{
    options.CbrBaseUrl = builder.Configuration["RateProviders:CbrBaseUrl"];
});

builder.Services.AddSingleton<ExchangeRateServiceImpl>();

var app = builder.Build();

app.UseServiceModel(builder =>
{
    builder.AddService<ExchangeRateServiceImpl>()
        .AddServiceEndpoint<ExchangeRateServiceImpl, Contracts.IExchangeRateService>(
            new BasicHttpBinding(),
            "/ExchangeRate.svc");
});

var serviceMetadataBehavior = app.Services.GetRequiredService<CoreWCF.Description.ServiceMetadataBehavior>();
serviceMetadataBehavior.HttpGetEnabled = true;

app.MapGet("/", () => "Currency Aggregator SOAP endpoint: /ExchangeRate.svc");

app.Run();
```

**Реализация контракта** — фрагмент `ExchangeRateServiceImpl.cs` (валидация и Fault):

```csharp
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
            new RateNotFoundFault { BaseCurrency = baseCurrency, QuoteCurrency = quoteCurrency, Message = $"Rate for {baseCurrency}/{quoteCurrency} was not found." },
            "Rate not found");
    // ... формирование GetRateResponse
}
```

---

## 6. Конфигурация (appsettings.json)

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "RateCache": {
    "TtlMinutes": 10
  },
  "RateProviders": {
    "CbrBaseUrl": "https://www.cbr-xml-daily.ru"
  }
}
```

- `RateCache:TtlMinutes` — время жизни кеша в минутах.
- `RateProviders:CbrBaseUrl` — базовый URL API ЦБ (cbr-xml-daily.ru).

---

## 7. Тесты (Tests)

Тесты проверяют `RateAggregatorService` с моками `IRateCache` и `IRateProvider` (xUnit + Moq).

**Пример: кеш hit, провайдер не вызывается** — `RateAggregatorServiceTests.cs`:

```csharp
[Fact]
public async Task GetRateAsync_ReturnsFromCache_WhenCacheHit()
{
    var cache = new Mock<IRateCache>();
    var provider = new Mock<IRateProvider>();
    var logger = new Mock<ILogger<RateAggregatorService>>();
    var cachedRate = new Rate
    {
        BaseCurrency = "USD",
        QuoteCurrency = "RUB",
        Value = 95m,
        Timestamp = DateTime.UtcNow,
        SourceId = "Cache"
    };
    cache.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(cachedRate);

    var aggregator = new RateAggregatorService(
        new[] { provider.Object },
        cache.Object,
        logger.Object,
        TimeSpan.FromMinutes(5));

    var result = await aggregator.GetRateAsync("USD", "RUB", null);

    Assert.NotNull(result);
    Assert.Equal(95m, result.Value);
    Assert.Equal("Cache", result.SourceId);
    provider.Verify(p => p.GetRateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
}
```

Всего в проекте четыре теста: кеш hit, cache miss с записью в кеш, отсутствие курса (null), агрегация списка валют из двух провайдеров.

---

## 8. Сборка и запуск

**Сборка:**
```cmd
dotnet build WCF_Core_Project.slnx
```

**Запуск хоста:**
```cmd
dotnet run --project src/Host/Host.csproj
```
По умолчанию приложение слушает `http://localhost:5xxx`. SOAP-эндпоинт: `http://localhost:5xxx/ExchangeRate.svc` (WSDL доступен при включённой метадате).

**Запуск тестов:**
```cmd
dotnet test WCF_Core_Project.slnx
```
Или двойной щелчок по `run-tests.cmd` в корне проекта — тесты выполнятся и окно консоли не закроется до нажатия клавиши.

**В Visual Studio:** тесты запускаются через **Тест** → **Обозреватель тестов** → **Запустить все**. Не используйте для тестов обычный запуск (F5) — так стартует проект Host.

---

## 9. Технологии

- **.NET 8**
- **CoreWCF** (CoreWCF.Primitives, CoreWCF.Http) — SOAP-сервис и привязки.
- **ASP.NET Core** — хостинг.
- **xUnit**, **Moq** — unit-тесты.
- **Microsoft.Extensions.\*** — логирование, HTTP-клиент, DI.
