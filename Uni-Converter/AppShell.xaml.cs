namespace Uni_Converter
{
    public partial class AppShell : Shell
    {
        public AppShell(MainPage mainPage)
        {
            InitializeComponent();
            Items.Add(new ShellContent
            {
                Title = "Конвертер валют",
                Content = mainPage,
                Route = "converter"
            });
        }
    }
}
