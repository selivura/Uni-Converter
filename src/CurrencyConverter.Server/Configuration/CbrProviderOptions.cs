namespace CurrencyConverter.Server.Configuration;

public sealed class CbrProviderOptions
{
    public string BaseUrl { get; set; } = "https://www.cbr-xml-daily.ru/";
    public int TimeoutSeconds { get; set; } = 10;
}
