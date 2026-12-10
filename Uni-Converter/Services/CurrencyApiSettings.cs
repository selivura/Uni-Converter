namespace Uni_Converter.Services;

public sealed class CurrencyApiSettings
{
#if DEBUG && ANDROID
    public Uri BaseAddress { get; } = new("http://10.0.2.2:5080/");
#elif DEBUG
    public Uri BaseAddress { get; } = new("http://localhost:5080/");
#else
    public Uri BaseAddress { get; } = new("https://localhost:5081/");
#endif
}
