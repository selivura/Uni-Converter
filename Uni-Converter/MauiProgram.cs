using CurrencyConverter.Mobile.Core.Services;
using CurrencyConverter.Mobile.Core.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using Uni_Converter.Services;

namespace Uni_Converter
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            builder.Services.AddSingleton(new CurrencyApiSettings());
            builder.Services.AddSingleton<CurrencyConverterViewModel>();
            builder.Services.AddSingleton<MainPage>();
            builder.Services.AddSingleton<IPreferences>(Preferences.Default);
            builder.Services.AddSingleton<IConverterStateStore, PreferencesConverterStateStore>();
            builder.Services.AddSingleton<IConversionService, CurrencyConversionService>();
            builder.Services.AddSingleton<ICurrencyApiClient>(services =>
            {
                var settings = services.GetRequiredService<CurrencyApiSettings>();
                var client = new HttpClient { BaseAddress = settings.BaseAddress, Timeout = TimeSpan.FromSeconds(15) };
                return new CurrencyApiClient(client);
            });

#if DEBUG
            builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}
