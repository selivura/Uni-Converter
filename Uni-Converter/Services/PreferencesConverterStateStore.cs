using System.Text.Json;
using CurrencyConverter.Mobile.Core.Models;
using CurrencyConverter.Mobile.Core.Services;
using Microsoft.Maui.Storage;

namespace Uni_Converter.Services;

public sealed class PreferencesConverterStateStore(IPreferences preferences) : IConverterStateStore
{
    private const string StateKey = "currency-converter-state-v1";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public ConverterState? Load()
    {
        var json = preferences.Get(StateKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        return JsonSerializer.Deserialize<ConverterState>(json, JsonOptions);
    }

    public void Save(ConverterState state)
    {
        preferences.Set(StateKey, JsonSerializer.Serialize(state, JsonOptions));
    }
}
