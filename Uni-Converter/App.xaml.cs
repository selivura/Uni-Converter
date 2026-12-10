using Microsoft.Extensions.DependencyInjection;

namespace Uni_Converter
{
    public partial class App : Application
    {
        private readonly IServiceProvider _services;

        public App(IServiceProvider services)
        {
            InitializeComponent();
            _services = services;
            UserAppTheme = AppTheme.Light;
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var mainPage = _services.GetRequiredService<MainPage>();
            return new Window(new AppShell(mainPage));
        }
    }
}
