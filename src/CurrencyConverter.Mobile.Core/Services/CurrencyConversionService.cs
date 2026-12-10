using CurrencyConverter.Shared.DTO;

namespace CurrencyConverter.Mobile.Core.Services;

public sealed class CurrencyConversionService : IConversionService
{
    public decimal Convert(
        decimal amount,
        CurrencyDto source,
        CurrencyDto target,
        IReadOnlyDictionary<string, CurrencyDto> rates)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(rates);

        var sourceRate = GetRate(source, rates);
        var targetRate = GetRate(target, rates);
        return decimal.Round(amount * sourceRate / targetRate, 2, MidpointRounding.AwayFromZero);
    }

    private static decimal GetRate(CurrencyDto currency, IReadOnlyDictionary<string, CurrencyDto> rates)
    {
        if (string.Equals(currency.CharCode, "RUB", StringComparison.OrdinalIgnoreCase))
        {
            return 1m;
        }

        if (!rates.TryGetValue(currency.CharCode, out var rateCurrency) || rateCurrency.Nominal <= 0 || rateCurrency.Value <= 0)
        {
            throw new InvalidOperationException($"No valid rate is available for {currency.CharCode}.");
        }

        return rateCurrency.Value / rateCurrency.Nominal;
    }
}
