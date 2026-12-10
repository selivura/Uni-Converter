using System.Text.Json.Serialization;

namespace CurrencyConverter.Shared.DTO;

public sealed record CurrencyDto(string CharCode, string Name, int Nominal, decimal Value)
{
    [JsonIgnore]
    public string DisplayName => $"{Name} ({CharCode})";
}
