
using Newtonsoft.Json;
using CurrencyConverter.Shared.DTO;

namespace CurrencyConverter.Server.Services;

public sealed class CbrDailyJsonClient(
    HttpClient httpClient,
    ILogger<CbrDailyJsonClient> logger) : ICbrRatesProvider
{
    public async Task<ProviderRates?> GetRatesAsync(DateOnly date, bool isCurrentDate, CancellationToken cancellationToken)
    {
        var relativeUri = isCurrentDate
            ? "daily_json.js?json"
            : $"archive/{date:yyyy}/{date:MM}/{date:dd}/daily_json.js?json";

        try
        {
            using var response = await httpClient.GetAsync(relativeUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                logger.LogInformation("CBR has no archive for {RequestedDate}", date);
                return null;
            }

            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var root = JsonConvert.DeserializeObject<CbrResponse>(json)
                ?? throw new JsonException("Required CBR fields are missing.");

            return ParseResponse(root);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RatesProviderUnavailableException("The currency-rate provider request timed out.");
        }
        catch (RatesProviderUnavailableException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Currency-rate provider request failed for {RequestedDate}", date);
            throw new RatesProviderUnavailableException("The currency-rate provider is unavailable.", ex);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Currency-rate provider returned invalid JSON for {RequestedDate}", date);
            throw new RatesProviderUnavailableException("The currency-rate provider returned invalid data.", ex);
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(ex, "Currency-rate provider response was malformed for {RequestedDate}", date);
            throw new RatesProviderUnavailableException("The currency-rate provider returned invalid data.", ex);
        }
    }

    private static ProviderRates? ParseResponse(CbrResponse root)
    {
        if (root.Date == default || root.Valute is null)
        {
            throw new JsonException("Required CBR fields are missing.");
        }

        var currencies = root.Valute.Values
            .Where(currency =>
                currency is not null &&
                !string.IsNullOrWhiteSpace(currency.CharCode) &&
                !string.IsNullOrWhiteSpace(currency.Name) &&
                currency.Nominal > 0 &&
                currency.Value > 0)
            .Select(currency => new CurrencyDto(
                currency!.CharCode!,
                currency.Name!,
                currency.Nominal,
                currency.Value))
            .ToList();

        if (currencies.Count == 0)
        {
            return null;
        }

        currencies.RemoveAll(currency =>
            string.Equals(currency.CharCode, "RUB", StringComparison.OrdinalIgnoreCase));

        currencies.Add(new CurrencyDto("RUB", "Russian Ruble", 1, 1m));

        currencies.Sort((left, right) =>
            StringComparer.OrdinalIgnoreCase.Compare(left.CharCode, right.CharCode));

        return new ProviderRates(DateOnly.FromDateTime(root.Date.Date), currencies);
    }

    private sealed class CbrResponse
    {
        [JsonProperty("Date")]
        public DateTime Date { get; set; }

        [JsonProperty("Valute")]
        public Dictionary<string, CbrCurrency>? Valute { get; set; }
    }

    private sealed class CbrCurrency
    {
        [JsonProperty("CharCode")]
        public string? CharCode { get; set; }

        [JsonProperty("Name")]
        public string? Name { get; set; }

        [JsonProperty("Nominal")]
        public int Nominal { get; set; }

        [JsonProperty("Value")]
        public decimal Value { get; set; }
    }
}
