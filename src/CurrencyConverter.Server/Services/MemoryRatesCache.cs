using System.Collections.Concurrent;
using CurrencyConverter.Server.Configuration;
using CurrencyConverter.Shared.DTO;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace CurrencyConverter.Server.Services;

public sealed class MemoryRatesCache(
    IMemoryCache memoryCache,
    IOptions<RatesOptions> options,
    ILogger<MemoryRatesCache> logger) : IRatesCache
{
    private readonly ConcurrentDictionary<DateOnly, SemaphoreSlim> _locks = new();

    public async Task<RatesResponse> GetOrCreateAsync(
        DateOnly date,
        bool isCurrentDate,
        Func<CancellationToken, Task<RatesResponse>> factory,
        CancellationToken cancellationToken)
    {
        var key = $"rates:{date:yyyy-MM-dd}";
        if (memoryCache.TryGetValue<RatesResponse>(key, out var cached) && cached is not null)
        {
            return cached;
        }

        var gate = _locks.GetOrAdd(date, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (memoryCache.TryGetValue<RatesResponse>(key, out cached) && cached is not null)
            {
                return cached;
            }

            try
            {
                var result = await factory(cancellationToken);
                memoryCache.Set(key, result, CreatePrimaryExpiration(isCurrentDate));
                memoryCache.Set($"{key}:stale", result, TimeSpan.FromDays(Math.Max(1, options.Value.StaleCacheDays)));
                return result;
            }
            catch (RatesProviderUnavailableException) when (!cancellationToken.IsCancellationRequested &&
                                                               memoryCache.TryGetValue<RatesResponse>($"{key}:stale", out _))
            {
                logger.LogWarning("Returning stale cached rates for {RequestedDate} after provider outage", date);
                return memoryCache.Get<RatesResponse>($"{key}:stale")!;
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private MemoryCacheEntryOptions CreatePrimaryExpiration(bool isCurrentDate)
    {
        var lifetime = isCurrentDate
            ? TimeSpan.FromSeconds(Math.Max(1, options.Value.CurrentCacheSeconds))
            : TimeSpan.FromMinutes(Math.Max(1, options.Value.HistoricalCacheMinutes));
        return new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = lifetime };
    }
}
