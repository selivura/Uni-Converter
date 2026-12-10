using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CurrencyConverter.Mobile.Core.Services;
using CurrencyConverter.Shared.DTO;

namespace Uni_Converter.Services;

public sealed class CurrencyApiClient(HttpClient httpClient) : ICurrencyApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<CurrencyDto>> GetCurrenciesAsync(CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync("api/currencies", cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        var payload = document.RootElement;
        if (payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("currencies", out var currenciesElement))
        {
            payload = currenciesElement;
        }

        return payload.Deserialize<List<CurrencyDto>>(JsonOptions)
            ?? throw new JsonException("The currencies endpoint returned an empty payload.");
    }

    public async Task<RatesResponse> GetRatesAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var dateText = date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        using var response = await httpClient.GetAsync($"api/rates/{dateText}", cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<RatesResponse>(JsonOptions, cancellationToken).ConfigureAwait(false)
            ?? throw new JsonException("The rates endpoint returned an empty payload.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = response.StatusCode switch
        {
            HttpStatusCode.BadRequest => "Указана некорректная дата.",
            HttpStatusCode.NotFound => "Для выбранной даты не удалось найти курсы.",
            HttpStatusCode.ServiceUnavailable => "Источник курсов временно недоступен.",
            _ => "Сервер валют временно недоступен. Попробуйте позже."
        };

        try
        {
            var apiError = await response.Content.ReadFromJsonAsync<ApiErrorResponse>(JsonOptions, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(apiError?.Message))
            {
                message = apiError.Message;
            }
        }
        catch (JsonException)
        {
        }

        throw new HttpRequestException(message, null, response.StatusCode);
    }
}
