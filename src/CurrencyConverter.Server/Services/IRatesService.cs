using CurrencyConverter.Shared.DTO;

namespace CurrencyConverter.Server.Services;

public interface IRatesService
{
    Task<RatesResponse> GetCurrentAsync(CancellationToken cancellationToken);
    Task<RatesResponse> GetRatesAsync(DateOnly requestedDate, CancellationToken cancellationToken);
}
