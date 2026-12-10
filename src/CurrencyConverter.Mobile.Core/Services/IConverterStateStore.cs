using CurrencyConverter.Mobile.Core.Models;

namespace CurrencyConverter.Mobile.Core.Services;

public interface IConverterStateStore
{
    ConverterState? Load();

    void Save(ConverterState state);
}
