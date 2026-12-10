namespace CurrencyConverter.Server.Configuration;

public sealed class RatesOptions
{
    public int MaxLookbackDays { get; set; } = 14;
    public int CurrentCacheSeconds { get; set; } = 120;
    public int HistoricalCacheMinutes { get; set; } = 360;
    public int StaleCacheDays { get; set; } = 30;
}
