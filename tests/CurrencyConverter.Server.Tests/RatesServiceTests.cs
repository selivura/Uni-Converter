using System.Net;
using CurrencyConverter.Server.Configuration;
using CurrencyConverter.Server.Services;
using CurrencyConverter.Shared.DTO;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CurrencyConverter.Server.Tests;

public sealed class RatesServiceTests
{
    private static readonly DateOnly Today = new(2025, 6, 10);

    [Fact]
    public async Task BackwardSearchReturnsAvailablePreviousDateAndAddsRub()
    {
        var requested = new DateOnly(2025, 6, 8);
        var requestedPaths = new List<string>();
        var handler = new MockHttpMessageHandler((request, _) =>
        {
            requestedPaths.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(requestedPaths.Count < 3
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : JsonResponse(RatesJson("2025-06-06")));
        });
        var provider = CreateProvider(handler);
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(provider, memory, new RatesOptions { MaxLookbackDays = 2 });

        var result = await service.GetRatesAsync(requested, CancellationToken.None);

        Assert.Equal(requested, result.RequestedDate);
        Assert.Equal(new DateOnly(2025, 6, 6), result.ActualDate);
        Assert.True(result.IsFallback);
        Assert.Contains(result.Currencies, currency => currency.CharCode == "RUB" && currency.Nominal == 1 && currency.Value == 1m);
        Assert.Equal(3, requestedPaths.Count);
        Assert.Contains("archive/2025/06/08/daily_json.js?json", requestedPaths[0]);
        Assert.Contains("archive/2025/06/06/daily_json.js?json", requestedPaths[2]);
    }

    [Fact]
    public async Task CacheMissCallsProviderAndRepeatedReadUsesCachedRates()
    {
        var requestCount = 0;
        var handler = new MockHttpMessageHandler((_, _) =>
        {
            Interlocked.Increment(ref requestCount);
            return Task.FromResult(JsonResponse(RatesJson("2025-06-09")));
        });
        var provider = CreateProvider(handler);
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(provider, memory, new RatesOptions());
        var requested = new DateOnly(2025, 6, 9);

        var first = await service.GetRatesAsync(requested, CancellationToken.None);
        var second = await service.GetRatesAsync(requested, CancellationToken.None);

        Assert.Equal(first, second);
        Assert.Equal(1, requestCount);
    }

    [Fact]
    public async Task ProviderOutageReturnsPreviouslyCachedStaleRates()
    {
        var requestCount = 0;
        var handler = new MockHttpMessageHandler((_, _) =>
        {
            if (Interlocked.Increment(ref requestCount) == 1)
            {
                return Task.FromResult(JsonResponse(RatesJson("2025-06-10")));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });
        var provider = CreateProvider(handler);
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(provider, memory, new RatesOptions { CurrentCacheSeconds = 1, StaleCacheDays = 2 });
        var requested = Today;
        var original = await service.GetRatesAsync(requested, CancellationToken.None);

        await Task.Delay(TimeSpan.FromSeconds(1.1));
        var fallback = await service.GetRatesAsync(requested, CancellationToken.None);

        Assert.Equal(original, fallback);
        Assert.Equal(2, requestCount);
    }

    [Fact]
    public async Task BackwardSearchStopsAtConfiguredMaximumLookback()
    {
        var requestCount = 0;
        var handler = new MockHttpMessageHandler((_, _) =>
        {
            Interlocked.Increment(ref requestCount);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });
        var provider = CreateProvider(handler);
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(provider, memory, new RatesOptions { MaxLookbackDays = 2 });

        await Assert.ThrowsAsync<RatesNotFoundException>(() =>
            service.GetRatesAsync(new DateOnly(2025, 6, 8), CancellationToken.None));

        Assert.Equal(3, requestCount);
    }

    [Fact]
    public async Task CurrentRatesUseCurrentProviderEndpoint()
    {
        string? path = null;
        var handler = new MockHttpMessageHandler((request, _) =>
        {
            path = request.RequestUri!.PathAndQuery;
            return Task.FromResult(JsonResponse(RatesJson("2025-06-10")));
        });
        var provider = CreateProvider(handler);
        using var memory = new MemoryCache(new MemoryCacheOptions());
        var service = CreateService(provider, memory, new RatesOptions());

        await service.GetCurrentAsync(CancellationToken.None);

        Assert.Equal("/daily_json.js?json", path);
    }

    private static RatesService CreateService(ICbrRatesProvider provider, IMemoryCache memory, RatesOptions ratesOptions) =>
        new(provider,
            new MemoryRatesCache(memory, Options.Create(ratesOptions), NullLogger<MemoryRatesCache>.Instance),
            Options.Create(ratesOptions),
            new FixedTimeProvider(Today),
            NullLogger<RatesService>.Instance);

    private static CbrDailyJsonClient CreateProvider(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://rates.test/") },
            NullLogger<CbrDailyJsonClient>.Instance);

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
    };

    private static string RatesJson(string date) => $$"""
        {
          "Date": "{{date}}T12:00:00+03:00",
          "Valute": {
            "USD": { "CharCode": "USD", "Name": "US Dollar", "Nominal": 1, "Value": 89.5 }
          }
        }
        """;

    private sealed class FixedTimeProvider(DateOnly date) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => date.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);
    }

    private sealed class MockHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
