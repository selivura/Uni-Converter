using System.Globalization;
using CurrencyConverter.Server.Services;
using CurrencyConverter.Shared.DTO;
using Microsoft.AspNetCore.Mvc;

namespace CurrencyConverter.Server.Controllers;

[ApiController]
[Route("api")]
public sealed class RatesController(IRatesService ratesService) : ControllerBase
{
    [HttpGet("currencies")]
    public async Task<IActionResult> GetCurrencies(CancellationToken cancellationToken)
    {
        try
        {
            var rates = await ratesService.GetCurrentAsync(cancellationToken);
            return Ok(rates.Currencies);
        }
        catch (RatesNotFoundException ex)
        {
            return NotFound(new ApiErrorResponse("rates_not_found", ex.Message));
        }
        catch (RatesProviderUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse("provider_unavailable", ex.Message));
        }
    }

    [HttpGet("rates/{date}")]
    public async Task<IActionResult> GetRates(string date, CancellationToken cancellationToken)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var requestedDate))
        {
            return BadRequest(new ApiErrorResponse("invalid_date", "Date must use the yyyy-MM-dd format."));
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (requestedDate > today)
        {
            return BadRequest(new ApiErrorResponse("invalid_date", "A future date cannot be requested."));
        }

        try
        {
            return Ok(await ratesService.GetRatesAsync(requestedDate, cancellationToken));
        }
        catch (RatesNotFoundException ex)
        {
            return NotFound(new ApiErrorResponse("rates_not_found", ex.Message));
        }
        catch (RatesProviderUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ApiErrorResponse("provider_unavailable", ex.Message));
        }
    }
}
