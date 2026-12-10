using CurrencyConverter.Server.Controllers;
using CurrencyConverter.Server.Services;
using CurrencyConverter.Shared.DTO;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CurrencyConverter.Server.Tests;

public sealed class RatesControllerTests
{
    [Fact]
    public async Task GetCurrencies_ReturnsCurrencyArray()
    {
        var currencies = new[] { new CurrencyDto("RUB", "Российский рубль", 1, 1m) };
        var controller = new RatesController(new StubRatesService(new RatesResponse(
            new DateOnly(2025, 1, 1), new DateOnly(2025, 1, 1), false, currencies)));

        var result = await controller.GetCurrencies(CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);
        var payload = Assert.IsAssignableFrom<IReadOnlyList<CurrencyDto>>(okResult.Value);
        Assert.Equal(currencies, payload);
    }

    private sealed class StubRatesService(RatesResponse response) : IRatesService
    {
        public Task<RatesResponse> GetCurrentAsync(CancellationToken cancellationToken) => Task.FromResult(response);

        public Task<RatesResponse> GetRatesAsync(DateOnly requestedDate, CancellationToken cancellationToken) =>
            Task.FromResult(response with { RequestedDate = requestedDate });
    }
}
