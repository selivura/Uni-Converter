using CurrencyConverter.Server.Configuration;
using CurrencyConverter.Server.Services;
using CurrencyConverter.Shared.DTO;
using Microsoft.AspNetCore.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls(builder.Configuration["Urls"] ?? builder.Configuration["ASPNETCORE_URLS"] ?? "http://0.0.0.0:5080");
builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<RatesOptions>(builder.Configuration.GetSection("Rates"));
builder.Services.Configure<CbrProviderOptions>(builder.Configuration.GetSection("Provider"));
builder.Services.AddHttpClient<ICbrRatesProvider, CbrDailyJsonClient>((services, client) =>
{
    var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<CbrProviderOptions>>().Value;
    client.BaseAddress = new Uri(options.BaseUrl.EndsWith('/') ? options.BaseUrl : options.BaseUrl + '/');
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 1, 120));
});
builder.Services.AddSingleton<IRatesCache, MemoryRatesCache>();
builder.Services.AddSingleton<IRatesService, RatesService>();

var app = builder.Build();
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    context.RequestServices.GetRequiredService<ILogger<Program>>()
        .LogError(exception, "An unhandled error occurred while processing {Path}", context.Request.Path);
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new ApiErrorResponse("internal_error", "An unexpected server error occurred."));
}));
app.MapControllers();
app.Run();

public partial class Program;
