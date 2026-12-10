using CurrencyConverter.Shared.DTO;

namespace CurrencyConverter.Server.Services;

public interface ICbrRatesProvider
{
    Task<ProviderRates?> GetRatesAsync(DateOnly date, bool isCurrentDate, CancellationToken cancellationToken);
}

public sealed record ProviderRates(DateOnly ActualDate, IReadOnlyList<CurrencyDto> Currencies);
