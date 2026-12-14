
using System.Collections.Generic;
using CurrencyConverter.Server.Configuration;
using CurrencyConverter.Server.Services;
using CurrencyConverter.Shared.DTO;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace CurrencyConverter.Server.Tests;

public sealed class RatesServiceTests
{
    private static readonly DateOnly Today = new(2025, 6, 10);

    [Fact]
    public async Task BackwardSearchReturnsAvailablePreviousDateAndAddsRub()
    {
        var requested = new DateOnly(2025, 6, 8);
        var provider = new Mock<ICbrRatesProvider>();

        provider
            .SetupSequence(x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProviderRates?)null)
            .ReturnsAsync((ProviderRates?)null)
            .ReturnsAsync(Rates("2025-06-06"));

        using var memory = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(provider.Object, memory, new RatesOptions { MaxLookbackDays = 2 });

        var result = await service.GetRatesAsync(requested, CancellationToken.None);

        Assert.Equal(requested, result.RequestedDate);
        Assert.Equal(new DateOnly(2025, 6, 6), result.ActualDate);
        Assert.True(result.IsFallback);

        Assert.Contains(result.Currencies, currency =>
            currency.CharCode == "RUB" &&
            currency.Nominal == 1 &&
            currency.Value == 1m);

        var calls = provider.Invocations
            .Where(x => x.Method.Name == nameof(ICbrRatesProvider.GetRatesAsync))
            .ToList();

        Assert.Equal(3, calls.Count);
        Assert.Equal(requested, calls[0].Arguments[0]);
        Assert.Equal(new DateOnly(2025, 6, 6), calls[2].Arguments[0]);
    }

    [Fact]
    public async Task CacheMissCallsProviderAndRepeatedReadUsesCachedRates()
    {
        var provider = new Mock<ICbrRatesProvider>();

        provider
            .Setup(x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Rates("2025-06-09"));

        using var memory = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(provider.Object, memory, new RatesOptions());

        var requested = new DateOnly(2025, 6, 9);

        var first = await service.GetRatesAsync(requested, CancellationToken.None);
        var second = await service.GetRatesAsync(requested, CancellationToken.None);

        Assert.Equal(first, second);

        provider.Verify(
            x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProviderOutageReturnsPreviouslyCachedStaleRates()
    {
        var provider = new Mock<ICbrRatesProvider>();

        provider
            .SetupSequence(x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Rates("2025-06-10"))
            .ThrowsAsync(new RatesProviderUnavailableException("Provider unavailable."));

        using var memory = new MemoryCache(new MemoryCacheOptions());

        var service = CreateService(
            provider.Object,
            memory,
            new RatesOptions
            {
                CurrentCacheSeconds = 1,
                StaleCacheDays = 2
            });

        var original = await service.GetRatesAsync(Today, CancellationToken.None);

        await Task.Delay(TimeSpan.FromSeconds(1.1));

        var fallback = await service.GetRatesAsync(Today, CancellationToken.None);

        Assert.Equal(original, fallback);

        provider.Verify(
            x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task BackwardSearchStopsAtConfiguredMaximumLookback()
    {
        var provider = new Mock<ICbrRatesProvider>();

        provider
            .Setup(x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProviderRates?)null);

        using var memory = new MemoryCache(new MemoryCacheOptions());

        var service = CreateService(
            provider.Object,
            memory,
            new RatesOptions { MaxLookbackDays = 2 });

        await Assert.ThrowsAsync<RatesNotFoundException>(() =>
            service.GetRatesAsync(new DateOnly(2025, 6, 8), CancellationToken.None));

        provider.Verify(
            x => x.GetRatesAsync(It.IsAny<DateOnly>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()),
            Times.Exactly(3));
    }

    private static RatesService CreateService(
        ICbrRatesProvider provider,
        IMemoryCache memory,
        RatesOptions ratesOptions) =>
        new(
            provider,
            new MemoryRatesCache(
                memory,
                Options.Create(ratesOptions),
                NullLogger<MemoryRatesCache>.Instance),
            Options.Create(ratesOptions),
            new FixedTimeProvider(Today),
            NullLogger<RatesService>.Instance);

    private static ProviderRates Rates(string date) =>
    new(
        DateOnly.Parse(date),
        [
            new CurrencyDto("RUB", "Russian Ruble", 1, 1m),
            new CurrencyDto("USD", "US Dollar", 1, 89.5m)
        ]);

    private sealed class FixedTimeProvider(DateOnly date) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() =>
            date.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);
    }
}
