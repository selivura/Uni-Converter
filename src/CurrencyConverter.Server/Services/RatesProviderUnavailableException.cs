namespace CurrencyConverter.Server.Services;

public sealed class RatesProviderUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
