namespace CurrencyConverter.Shared.DTO;

public sealed record RatesResponse(
    DateOnly RequestedDate,
    DateOnly ActualDate,
    bool IsFallback,
    IReadOnlyList<CurrencyDto> Currencies);
