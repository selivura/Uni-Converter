using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CurrencyConverter.Mobile.Core.Models;
using CurrencyConverter.Mobile.Core.Services;
using CurrencyConverter.Shared.DTO;

namespace CurrencyConverter.Mobile.Core.ViewModels;

public partial class CurrencyConverterViewModel : ObservableObject
{
    private static readonly CultureInfo RussianCulture = CultureInfo.GetCultureInfo("ru-RU");
    private readonly ICurrencyApiClient _apiClient;
    private readonly IConversionService _conversionService;
    private readonly IConverterStateStore _stateStore;
    private CancellationTokenSource? _ratesCancellation;
    private IReadOnlyDictionary<string, CurrencyDto> _rates = new Dictionary<string, CurrencyDto>(StringComparer.OrdinalIgnoreCase);
    private bool _restoring;
    private bool _firstAmountIsSource = true;
    private bool _updatingAmounts;
    private bool _initializationComplete;
    private RatesResponse? _lastRates;

    public CurrencyConverterViewModel(
        ICurrencyApiClient apiClient,
        IConversionService conversionService,
        IConverterStateStore stateStore)
    {
        _apiClient = apiClient;
        _conversionService = conversionService;
        _stateStore = stateStore;
        Currencies = [];
        RestoreState();
    }

    public ObservableCollection<CurrencyDto> Currencies { get; }

    [ObservableProperty]
    private CurrencyDto? selectedFromCurrency;

    [ObservableProperty]
    private CurrencyDto? selectedToCurrency;

    [ObservableProperty]
    private DateTime selectedDate = DateTime.Today;

    [ObservableProperty]
    private string fromAmount = "1";

    [ObservableProperty]
    private string toAmount = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [ObservableProperty]
    private string inputErrorMessage = string.Empty;

    [ObservableProperty]
    private string actualRateDateMessage = string.Empty;

    [RelayCommand]
    private async Task InitializeAsync()
    {
        if (_initializationComplete)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            var currencies = await _apiClient.GetCurrenciesAsync(CancellationToken.None);
            SetCurrencies(currencies);
        }
        catch (HttpRequestException)
        {
            SetCurrenciesFromStoredRates();
            ErrorMessage = "Не удалось подключиться к серверу. Проверьте подключение к интернету.";
        }
        catch (JsonException)
        {
            SetCurrenciesFromStoredRates();
            ErrorMessage = "Сервер вернул данные в неверном формате.";
        }
        catch (OperationCanceledException)
        {
            SetCurrenciesFromStoredRates();
            ErrorMessage = "Сервер не ответил вовремя.";
        }
        catch (InvalidOperationException)
        {
            SetCurrenciesFromStoredRates();
            ErrorMessage = "Не удалось загрузить список валют.";
        }

        if (Currencies.Count > 0)
        {
            SelectedFromCurrency ??= FindCurrency("USD") ?? Currencies[0];
            SelectedToCurrency ??= FindCurrency("RUB") ?? Currencies.FirstOrDefault(currency => currency.CharCode != SelectedFromCurrency.CharCode);
            _initializationComplete = true;
            RecalculateAndPersist();
            await LoadRatesAsync();
        }
        else if (string.IsNullOrEmpty(ErrorMessage))
        {
            ErrorMessage = "Список валют пуст.";
        }

        IsBusy = false;
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task LoadRatesAsync()
    {
        _ratesCancellation?.Cancel();
        _ratesCancellation?.Dispose();
        _ratesCancellation = new CancellationTokenSource();
        var cancellationToken = _ratesCancellation.Token;
        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var response = await _apiClient.GetRatesAsync(DateOnly.FromDateTime(SelectedDate), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            _lastRates = response;
            _rates = response.Currencies.ToDictionary(currency => currency.CharCode, StringComparer.OrdinalIgnoreCase);
            SetCurrencies(response.Currencies);
            SelectedFromCurrency = FindCurrency(SelectedFromCurrency?.CharCode);
            SelectedToCurrency = FindCurrency(SelectedToCurrency?.CharCode);
            ActualRateDateMessage = $"Курс на {response.ActualDate.ToDateTime(TimeOnly.MinValue).ToString("d MMMM yyyy", RussianCulture)}";
            RecalculateAndPersist();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "Не удалось получить курсы. Проверьте подключение к серверу.";
        }
        catch (JsonException)
        {
            ErrorMessage = "Сервер вернул данные в неверном формате.";
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = "Сервер не ответил вовремя.";
        }
        catch (InvalidOperationException)
        {
            ErrorMessage = "Не удалось обновить курсы валют.";
        }
        finally
        {
            if (_ratesCancellation?.Token == cancellationToken)
            {
                IsBusy = false;
            }
        }
    }

    partial void OnSelectedFromCurrencyChanged(CurrencyDto? value)
    {
        if (!_restoring)
        {
            RecalculateAndPersist();
        }
    }

    partial void OnSelectedToCurrencyChanged(CurrencyDto? value)
    {
        if (!_restoring)
        {
            RecalculateAndPersist();
        }
    }

    partial void OnSelectedDateChanged(DateTime value)
    {
        if (_initializationComplete && !_restoring)
        {
            SaveState();
            LoadRatesCommand.Execute(null);
        }
    }

    partial void OnFromAmountChanged(string value)
    {
        if (!_updatingAmounts)
        {
            _firstAmountIsSource = true;
            RecalculateAndPersist();
        }
    }

    partial void OnToAmountChanged(string value)
    {
        if (!_updatingAmounts)
        {
            _firstAmountIsSource = false;
            RecalculateAndPersist();
        }
    }

    private void RestoreState()
    {
        var state = _stateStore.Load();
        if (state is null)
        {
            return;
        }

        _restoring = true;
        try
        {
            SelectedDate = state.SelectedDate.ToDateTime(TimeOnly.MinValue);
            FromAmount = state.FromAmount;
            ToAmount = state.ToAmount;
            _firstAmountIsSource = state.FirstAmountIsSource;
            _lastRates = state.LastRates;
            if (_lastRates is not null)
            {
                _rates = _lastRates.Currencies.ToDictionary(currency => currency.CharCode, StringComparer.OrdinalIgnoreCase);
                SetCurrencies(_lastRates.Currencies);
                SelectedFromCurrency = FindCurrency(state.FromCurrencyCode);
                SelectedToCurrency = FindCurrency(state.ToCurrencyCode);
                ActualRateDateMessage = $"Курс на {_lastRates.ActualDate.ToDateTime(TimeOnly.MinValue).ToString("d MMMM yyyy", RussianCulture)}";
            }
        }
        finally
        {
            _restoring = false;
        }
    }

    private void SetCurrencies(IEnumerable<CurrencyDto> currencies)
    {
        var selectedFromCode = SelectedFromCurrency?.CharCode;
        var selectedToCode = SelectedToCurrency?.CharCode;
        Currencies.Clear();
        foreach (var currency in currencies.OrderBy(currency => currency.Name, StringComparer.CurrentCulture))
        {
            Currencies.Add(currency);
        }

        SelectedFromCurrency = FindCurrency(selectedFromCode);
        SelectedToCurrency = FindCurrency(selectedToCode);
    }

    private void SetCurrenciesFromStoredRates()
    {
        if (_lastRates is not null && Currencies.Count == 0)
        {
            SetCurrencies(_lastRates.Currencies);
            _rates = _lastRates.Currencies.ToDictionary(currency => currency.CharCode, StringComparer.OrdinalIgnoreCase);
        }
    }

    private CurrencyDto? FindCurrency(string? code) =>
        code is null ? null : Currencies.FirstOrDefault(currency => string.Equals(currency.CharCode, code, StringComparison.OrdinalIgnoreCase));

    private void RecalculateAndPersist()
    {
        if (_restoring || _updatingAmounts)
        {
            return;
        }

        InputErrorMessage = string.Empty;
        var source = _firstAmountIsSource ? SelectedFromCurrency : SelectedToCurrency;
        var target = _firstAmountIsSource ? SelectedToCurrency : SelectedFromCurrency;
        var sourceText = _firstAmountIsSource ? FromAmount : ToAmount;
        if (source is null || target is null || sourceText.Length == 0)
        {
            SaveState();
            return;
        }

        if (!decimal.TryParse(sourceText, NumberStyles.Number, CultureInfo.CurrentCulture, out var amount) &&
            !decimal.TryParse(sourceText, NumberStyles.Number, CultureInfo.InvariantCulture, out amount))
        {
            InputErrorMessage = "Введите корректную сумму.";
            SaveState();
            return;
        }

        if (amount < 0)
        {
            InputErrorMessage = "Сумма не может быть отрицательной.";
            SaveState();
            return;
        }

        try
        {
            var converted = _conversionService.Convert(amount, source, target, _rates);
            _updatingAmounts = true;
            if (_firstAmountIsSource)
            {
                ToAmount = converted.ToString("0.00", CultureInfo.CurrentCulture);
            }
            else
            {
                FromAmount = converted.ToString("0.00", CultureInfo.CurrentCulture);
            }
        }
        catch (InvalidOperationException)
        {
            InputErrorMessage = "Для выбранной валюты нет курса на эту дату.";
        }
        catch (OverflowException)
        {
            InputErrorMessage = "Сумма слишком велика для конвертации.";
        }
        finally
        {
            _updatingAmounts = false;
        }

        SaveState();
    }

    private void SaveState()
    {
        if (_restoring)
        {
            return;
        }

        _stateStore.Save(new ConverterState(
            DateOnly.FromDateTime(SelectedDate),
            SelectedFromCurrency?.CharCode,
            SelectedToCurrency?.CharCode,
            FromAmount,
            ToAmount,
            _firstAmountIsSource,
            _lastRates));
    }
}
