namespace CurrencyConverter.Server.Services;

public sealed class RatesNotFoundException(DateOnly requestedDate)
    : Exception($"No currency rates were available on or before {requestedDate:yyyy-MM-dd} within the configured lookback period.")
{
    public DateOnly RequestedDate { get; } = requestedDate;
}
