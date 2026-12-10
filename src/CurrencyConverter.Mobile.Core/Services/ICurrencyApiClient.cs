using CurrencyConverter.Shared.DTO;

namespace CurrencyConverter.Mobile.Core.Services;

public interface ICurrencyApiClient
{
    Task<IReadOnlyList<CurrencyDto>> GetCurrenciesAsync(CancellationToken cancellationToken);

    Task<RatesResponse> GetRatesAsync(DateOnly date, CancellationToken cancellationToken);
}
