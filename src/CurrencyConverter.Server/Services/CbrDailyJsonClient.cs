using System.Globalization;
using System.Text.Json;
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
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return ParseResponse(document.RootElement);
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

    private static ProviderRates? ParseResponse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("Date", out var dateElement) ||
            !TryParseDate(dateElement, out var actualDate) ||
            !root.TryGetProperty("Valute", out var valute) || valute.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Required CBR fields are missing.");
        }

        var currencies = new List<CurrencyDto>();
        foreach (var currency in valute.EnumerateObject())
        {
            var value = currency.Value;
            if (!value.TryGetProperty("CharCode", out var codeElement) ||
                !value.TryGetProperty("Name", out var nameElement) ||
                !value.TryGetProperty("Nominal", out var nominalElement) ||
                !value.TryGetProperty("Value", out var valueElement))
            {
                continue;
            }

            var charCode = codeElement.GetString();
            var name = nameElement.GetString();
            if (string.IsNullOrWhiteSpace(charCode) || string.IsNullOrWhiteSpace(name) ||
                !nominalElement.TryGetInt32(out var nominal) || nominal <= 0 || !TryReadDecimal(valueElement, out var amount))
            {
                continue;
            }

            currencies.Add(new CurrencyDto(charCode, name, nominal, amount));
        }

        if (currencies.Count == 0)
        {
            return null;
        }

        currencies.RemoveAll(currency => string.Equals(currency.CharCode, "RUB", StringComparison.OrdinalIgnoreCase));
        currencies.Add(new CurrencyDto("RUB", "Russian Ruble", 1, 1m));
        currencies.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.CharCode, right.CharCode));
        return new ProviderRates(actualDate, currencies);
    }

    private static bool TryParseDate(JsonElement element, out DateOnly date)
    {
        if (element.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(element.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var timestamp))
        {
            date = DateOnly.FromDateTime(timestamp.DateTime);
            return true;
        }

        date = default;
        return false;
    }

    private static bool TryReadDecimal(JsonElement element, out decimal value)
    {
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.TryGetDecimal(out value);
        }

        if (element.ValueKind == JsonValueKind.String)
        {
            return decimal.TryParse(element.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out value);
        }

        value = default;
        return false;
    }
}
