using CurrencyConverter.Shared.DTO;

namespace CurrencyConverter.Server.Services;

public interface IRatesCache
{
    Task<RatesResponse> GetOrCreateAsync(
        DateOnly date,
        bool isCurrentDate,
        Func<CancellationToken, Task<RatesResponse>> factory,
        CancellationToken cancellationToken);
}
