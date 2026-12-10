using CurrencyConverter.Mobile.Core.ViewModels;

namespace Uni_Converter
{
    public partial class MainPage : ContentPage
    {
        public MainPage(CurrencyConverterViewModel viewModel)
        {
            InitializeComponent();
            BindingContext = viewModel;
            viewModel.InitializeCommand.Execute(null);
        }
    }
}
