using System.Text.Json;
using CurrencyConverter.Shared.DTO;
using Xunit;

namespace CurrencyConverter.Server.Tests;

public sealed class CurrencyDtoTests
{
    [Fact]
    public void DisplayNameCombinesNameAndCodeWithoutAddingItToJsonContract()
    {
        var currency = new CurrencyDto("USD", "US Dollar", 1, 89.5m);

        Assert.Equal("US Dollar (USD)", currency.DisplayName);
        var json = JsonSerializer.Serialize(currency);
        Assert.DoesNotContain("DisplayName", json, StringComparison.Ordinal);
    }
}
