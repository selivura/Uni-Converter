using CurrencyConverter.Shared.DTO;

namespace CurrencyConverter.Mobile.Core.Models;

public sealed record ConverterState(
    DateOnly SelectedDate,
    string? FromCurrencyCode,
    string? ToCurrencyCode,
    string FromAmount,
    string ToAmount,
    bool FirstAmountIsSource,
    RatesResponse? LastRates);
