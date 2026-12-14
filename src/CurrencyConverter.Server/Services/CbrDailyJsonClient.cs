using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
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
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);
            using var jsonReader = new JsonTextReader(reader);

            var root = await JObject.LoadAsync(jsonReader, cancellationToken);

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

    private static ProviderRates? ParseResponse(JObject root)
    {
        var dateToken = root["Date"];
        var valuteToken = root["Valute"];

        if (dateToken?.Type != JTokenType.String ||
            !DateTimeOffset.TryParse(dateToken.Value<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var timestamp) ||
            valuteToken is not JObject valute)
        {
            throw new JsonException("Required CBR fields are missing.");
        }

        var currencies = new List<CurrencyDto>();

        foreach (var currency in valute.Properties())
        {
            var value = currency.Value.ToObject<CbrCurrency>();

            if (value is null ||
                string.IsNullOrWhiteSpace(value.CharCode) ||
                string.IsNullOrWhiteSpace(value.Name) ||
                value.Nominal <= 0 ||
                value.Value <= 0)
            {
                continue;
            }

            currencies.Add(new CurrencyDto(
                value.CharCode,
                value.Name,
                value.Nominal,
                value.Value));
        }

        if (currencies.Count == 0)
        {
            return null;
        }

        currencies.RemoveAll(currency => string.Equals(currency.CharCode, "RUB", StringComparison.OrdinalIgnoreCase));

        currencies.Add(new CurrencyDto("RUB", "Russian Ruble", 1, 1m));

        currencies.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.CharCode, right.CharCode));

        return new ProviderRates(DateOnly.FromDateTime(timestamp.DateTime), currencies);
    }

    private sealed class CbrCurrency
    {
        public string? CharCode { get; set; }

        public string? Name { get; set; }

        public int Nominal { get; set; }

        public decimal Value { get; set; }
    }
}
