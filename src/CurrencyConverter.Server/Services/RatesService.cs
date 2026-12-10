using CurrencyConverter.Server.Configuration;
using CurrencyConverter.Shared.DTO;
using Microsoft.Extensions.Options;

namespace CurrencyConverter.Server.Services;

public sealed class RatesService(
    ICbrRatesProvider provider,
    IRatesCache cache,
    IOptions<RatesOptions> options,
    TimeProvider timeProvider,
    ILogger<RatesService> logger) : IRatesService
{
    public Task<RatesResponse> GetCurrentAsync(CancellationToken cancellationToken) =>
        GetRatesAsync(DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime), cancellationToken);

    public Task<RatesResponse> GetRatesAsync(DateOnly requestedDate, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        return cache.GetOrCreateAsync(requestedDate, requestedDate == today,
            token => LoadWithBackwardSearchAsync(requestedDate, today, token), cancellationToken);
    }

    private async Task<RatesResponse> LoadWithBackwardSearchAsync(
        DateOnly requestedDate,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var maxLookback = Math.Clamp(options.Value.MaxLookbackDays, 0, 3660);
        var earliestDayNumber = Math.Max(0, requestedDate.DayNumber - maxLookback);
        for (var dayNumber = requestedDate.DayNumber; dayNumber >= earliestDayNumber; dayNumber--)
        {
            var candidate = DateOnly.FromDayNumber(dayNumber);
            var providerRates = await provider.GetRatesAsync(candidate, candidate == today, cancellationToken);
            if (providerRates is null || providerRates.Currencies.Count == 0 || providerRates.ActualDate > requestedDate)
            {
                continue;
            }

            var isFallback = providerRates.ActualDate != requestedDate;
            if (isFallback)
            {
                logger.LogInformation("Using rates dated {ActualDate} for request {RequestedDate}", providerRates.ActualDate, requestedDate);
            }

            return new RatesResponse(requestedDate, providerRates.ActualDate, isFallback, providerRates.Currencies);
        }

        throw new RatesNotFoundException(requestedDate);
    }
}
