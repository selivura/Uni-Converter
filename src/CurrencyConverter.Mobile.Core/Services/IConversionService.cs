using CurrencyConverter.Shared.DTO;

namespace CurrencyConverter.Mobile.Core.Services;

public interface IConversionService
{
    decimal Convert(
        decimal amount,
        CurrencyDto source,
        CurrencyDto target,
        IReadOnlyDictionary<string, CurrencyDto> rates);
}
