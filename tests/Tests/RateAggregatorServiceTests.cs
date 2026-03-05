using Application;
using Domain;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Tests;

public class RateAggregatorServiceTests
{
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

    [Fact]
    public async Task GetRateAsync_ReturnsFromProvider_WhenCacheMiss()
    {
        var cache = new Mock<IRateCache>();
        cache.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Rate?)null);

        var provider = new Mock<IRateProvider>();
        var rate = new Rate
        {
            BaseCurrency = "USD",
            QuoteCurrency = "RUB",
            Value = 97m,
            Timestamp = DateTime.UtcNow,
            SourceId = "Mock"
        };
        provider.Setup(p => p.GetRateAsync("USD", "RUB", It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rate);
        provider.Setup(p => p.SourceId).Returns("Mock");

        var logger = new Mock<ILogger<RateAggregatorService>>();
        var aggregator = new RateAggregatorService(
            new[] { provider.Object },
            cache.Object,
            logger.Object,
            TimeSpan.FromMinutes(5));

        var result = await aggregator.GetRateAsync("USD", "RUB", null);

        Assert.NotNull(result);
        Assert.Equal(97m, result.Value);
        Assert.Equal("Mock", result.SourceId);
        cache.Verify(c => c.SetAsync(It.IsAny<string>(), It.IsAny<Rate>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetRateAsync_ReturnsNull_WhenNoProviderHasRate()
    {
        var cache = new Mock<IRateCache>();
        cache.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Rate?)null);

        var provider = new Mock<IRateProvider>();
        provider.Setup(p => p.GetRateAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Rate?)null);
        provider.Setup(p => p.SourceId).Returns("Empty");

        var logger = new Mock<ILogger<RateAggregatorService>>();
        var aggregator = new RateAggregatorService(
            new[] { provider.Object },
            cache.Object,
            logger.Object);

        var result = await aggregator.GetRateAsync("XXX", "YYY", null);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetAvailableCurrenciesAsync_AggregatesFromAllProviders()
    {
        var cache = new Mock<IRateCache>();
        var p1 = new Mock<IRateProvider>();
        p1.Setup(p => p.SourceId).Returns("P1");
        p1.Setup(p => p.GetAvailableCurrenciesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "USD", "EUR" });
        var p2 = new Mock<IRateProvider>();
        p2.Setup(p => p.SourceId).Returns("P2");
        p2.Setup(p => p.GetAvailableCurrenciesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "EUR", "GBP" });

        var logger = new Mock<ILogger<RateAggregatorService>>();
        var aggregator = new RateAggregatorService(
            new[] { p1.Object, p2.Object },
            cache.Object,
            logger.Object);

        var result = await aggregator.GetAvailableCurrenciesAsync();

        Assert.NotNull(result);
        Assert.Equal(3, result.Count);
        Assert.Contains("USD", result);
        Assert.Contains("EUR", result);
        Assert.Contains("GBP", result);
    }
}
