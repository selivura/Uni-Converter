using System.Collections.Concurrent;
using System.Globalization;
using CurrencyConverter.Mobile.Core.Models;
using CurrencyConverter.Mobile.Core.Services;
using CurrencyConverter.Mobile.Core.ViewModels;
using CurrencyConverter.Shared.DTO;
using Xunit;

namespace CurrencyConverter.Mobile.Tests;

public sealed class CurrencyConverterViewModelTests
{
    private static readonly DateOnly RateDate = new(2025, 1, 15);

    [Fact]
    public async Task Initialize_LoadsCurrencyList()
    {
        var (viewModel, api, _) = CreateViewModel();
        await viewModel.InitializeCommand.ExecuteAsync(null);
        Assert.Equal(3, viewModel.Currencies.Count);
        Assert.Equal(1, api.CurrencyCalls);
    }

    [Fact]
    public async Task Initialize_LoadsRates()
    {
        var initialState = new ConverterState(RateDate, null, null, "1", string.Empty, true, null);
        var (viewModel, api, _) = CreateViewModel(state: initialState);
        await viewModel.InitializeCommand.ExecuteAsync(null);
        Assert.Equal(RateDate, api.RequestedDates.Single());
        Assert.Contains("15 января 2025", viewModel.ActualRateDateMessage);
    }

    [Fact]
    public async Task Initialize_ReportsCurrencyLoadingFailure()
    {
        var api = new FakeApi { CurrencyException = new HttpRequestException() };
        var viewModel = CreateViewModel(api).ViewModel;
        await viewModel.InitializeCommand.ExecuteAsync(null);
        Assert.Contains("подключиться", viewModel.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Initialize_ReportsRateLoadingFailure()
    {
        var api = new FakeApi { RateException = new HttpRequestException() };
        var viewModel = CreateViewModel(api).ViewModel;
        await viewModel.InitializeCommand.ExecuteAsync(null);
        Assert.Contains("получить курсы", viewModel.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ChangingFirstCurrency_RecalculatesOtherAmount()
    {
        var (viewModel, _, _) = await InitializedViewModel();
        viewModel.FromAmount = "1";
        viewModel.SelectedFromCurrency = viewModel.Currencies.Single(currency => currency.CharCode == "EUR");
        Assert.Equal(100m, decimal.Parse(viewModel.ToAmount, CultureInfo.CurrentCulture));
    }

    [Fact]
    public async Task ChangingSecondCurrency_RecalculatesOtherAmount()
    {
        var (viewModel, _, _) = await InitializedViewModel();
        viewModel.SelectedToCurrency = viewModel.Currencies.Single(currency => currency.CharCode == "EUR");
        Assert.Equal(1.09m, decimal.Parse(viewModel.ToAmount, CultureInfo.CurrentCulture));
    }

    [Fact]
    public async Task ChangingFirstAmount_RecalculatesSecondAmount()
    {
        var (viewModel, _, _) = await InitializedViewModel();
        viewModel.FromAmount = "2";
        Assert.Equal(218m, decimal.Parse(viewModel.ToAmount, CultureInfo.CurrentCulture));
    }

    [Fact]
    public async Task ChangingSecondAmount_RecalculatesFirstAmount()
    {
        var (viewModel, _, _) = await InitializedViewModel();
        viewModel.SelectedToCurrency = viewModel.Currencies.Single(currency => currency.CharCode == "EUR");
        viewModel.ToAmount = "109";
        Assert.Equal(100m, decimal.Parse(viewModel.FromAmount, CultureInfo.CurrentCulture));
    }

    [Fact]
    public async Task Conversion_UsesExchangeRateRatio()
    {
        var (viewModel, _, _) = await InitializedViewModel();
        viewModel.FromAmount = "100";
        Assert.Equal(10900m, decimal.Parse(viewModel.ToAmount, CultureInfo.CurrentCulture));
    }

    [Fact]
    public async Task Conversion_AccountsForNominal()
    {
        var api = new FakeApi { Rates = BuildRates(("USD", "US Dollar", 10, 920m), ("EUR", "Euro", 1, 100m)) };
        var (viewModel, _, _) = await InitializedViewModel(api);
        viewModel.SelectedToCurrency = viewModel.Currencies.Single(currency => currency.CharCode == "EUR");
        viewModel.FromAmount = "1";
        Assert.Equal(0.92m, decimal.Parse(viewModel.ToAmount, CultureInfo.CurrentCulture));
    }

    [Fact]
    public async Task Conversion_UsesOneForRussianRuble()
    {
        var (viewModel, _, _) = await InitializedViewModel();
        viewModel.SelectedToCurrency = viewModel.Currencies.Single(currency => currency.CharCode == "RUB");
        viewModel.FromAmount = "1";
        Assert.Equal(109m, decimal.Parse(viewModel.ToAmount, CultureInfo.CurrentCulture));
    }

    [Fact]
    public async Task Conversion_ZeroProducesZero()
    {
        var (viewModel, _, _) = await InitializedViewModel();
        viewModel.FromAmount = "0";
        Assert.Equal(0m, decimal.Parse(viewModel.ToAmount, CultureInfo.CurrentCulture));
    }

    [Fact]
    public async Task Conversion_AcceptsLocalizedFractionalAmounts()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            var (viewModel, _, _) = await InitializedViewModel();
            viewModel.FromAmount = "1,5";
            Assert.Equal(163.5m, decimal.Parse(viewModel.ToAmount, CultureInfo.CurrentCulture));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public async Task InvalidAndNegativeAmounts_AreRejectedWithoutChangingOutput()
    {
        var (viewModel, _, _) = await InitializedViewModel();
        var output = viewModel.ToAmount;
        viewModel.FromAmount = "not-a-number";
        Assert.NotEmpty(viewModel.InputErrorMessage);
        Assert.Equal(output, viewModel.ToAmount);
        viewModel.FromAmount = "-1";
        Assert.Contains("отрицательной", viewModel.InputErrorMessage);
        Assert.Equal(output, viewModel.ToAmount);
    }

    [Fact]
    public async Task SelectingDate_RequestsNewRates()
    {
        var (viewModel, api, _) = await InitializedViewModel();
        await api.WaitForRateCallsAsync(1);
        viewModel.SelectedDate = new DateTime(2025, 1, 16);
        await api.WaitForRateCallsAsync(1);
        Assert.Contains(new DateOnly(2025, 1, 16), api.RequestedDates);
    }

    [Fact]
    public async Task FallbackRateDate_IsDisplayed()
    {
        var api = new FakeApi { Rates = BuildRates(("USD", "US Dollar", 1, 109m), ("EUR", "Euro", 1, 100m)), ActualDate = new DateOnly(2025, 1, 14) };
        var viewModel = CreateViewModel(api).ViewModel;
        await viewModel.InitializeCommand.ExecuteAsync(null);
        Assert.Contains("14 января 2025", viewModel.ActualRateDateMessage);
    }

    [Fact]
    public async Task Initialize_RestoresSelectedDateCurrenciesAmountsAndRates()
    {
        var stateRates = new RatesResponse(new DateOnly(2024, 4, 3), new DateOnly(2024, 4, 3), false, BuildRates(("USD", "US Dollar", 1, 109m), ("EUR", "Euro", 1, 100m)));
        var state = new ConverterState(new DateOnly(2024, 4, 3), "EUR", "RUB", "5", "550", true, stateRates);
        var (viewModel, _, _) = CreateViewModel(state: state);
        await viewModel.InitializeCommand.ExecuteAsync(null);
        Assert.Equal(new DateOnly(2024, 4, 3), DateOnly.FromDateTime(viewModel.SelectedDate));
        Assert.Equal("EUR", viewModel.SelectedFromCurrency?.CharCode);
        Assert.Equal("RUB", viewModel.SelectedToCurrency?.CharCode);
        Assert.Equal(500m, decimal.Parse(viewModel.ToAmount, CultureInfo.CurrentCulture));
        Assert.Contains(viewModel.Currencies, currency => currency.CharCode == "USD");
    }

    [Fact]
    public async Task Recalculation_DoesNotCreateFeedbackLoop()
    {
        var (viewModel, _, _) = await InitializedViewModel();
        var changes = 0;
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(viewModel.FromAmount) or nameof(viewModel.ToAmount))
            {
                changes++;
            }
        };
        viewModel.FromAmount = "3";
        Assert.InRange(changes, 1, 2);
        Assert.Equal(327m, decimal.Parse(viewModel.ToAmount, CultureInfo.CurrentCulture));
    }

    [Fact]
    public async Task ChangingDate_CancelsPreviousRatesRequest()
    {
        var api = new FakeApi { BlockSecondRatesCall = true };
        var viewModel = CreateViewModel(api).ViewModel;
        await viewModel.InitializeCommand.ExecuteAsync(null);
        await api.WaitForRateCallsAsync(1);
        viewModel.SelectedDate = new DateTime(2025, 1, 16);
        await api.SecondCallStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        viewModel.SelectedDate = new DateTime(2025, 1, 17);
        await api.WaitForRateCallsAsync(1);
        await api.SecondCallCancelled.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Contains(new DateOnly(2025, 1, 17), api.RequestedDates);
    }

    private static async Task<(CurrencyConverterViewModel ViewModel, FakeApi Api, FakeStateStore Store)> InitializedViewModel(FakeApi? api = null)
    {
        var setup = CreateViewModel(api);
        await setup.ViewModel.InitializeCommand.ExecuteAsync(null);
        return setup;
    }

    private static (CurrencyConverterViewModel ViewModel, FakeApi Api, FakeStateStore Store) CreateViewModel(FakeApi? api = null, ConverterState? state = null)
    {
        api ??= new FakeApi();
        var store = new FakeStateStore { State = state };
        return (new CurrencyConverterViewModel(api, new CurrencyConversionService(), store), api, store);
    }

    private static IReadOnlyList<CurrencyDto> BuildRates(params (string Code, string Name, int Nominal, decimal Value)[] values) =>
        values.Select(value => new CurrencyDto(value.Code, value.Name, value.Nominal, value.Value))
            .Append(new CurrencyDto("RUB", "Российский рубль", 1, 1m))
            .ToArray();

    private sealed class FakeApi : ICurrencyApiClient
    {
        private int _rateCalls;
        public int CurrencyCalls { get; private set; }
        public Exception? CurrencyException { get; init; }
        public Exception? RateException { get; init; }
        public IReadOnlyList<CurrencyDto> Rates { get; init; } = BuildRates(("USD", "US Dollar", 1, 109m), ("EUR", "Euro", 1, 100m));
        public DateOnly? ActualDate { get; init; }
        public bool BlockSecondRatesCall { get; init; }
        public ConcurrentQueue<DateOnly> RequestedDates { get; } = new();
        public TaskCompletionSource SecondCallStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource SecondCallCancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly SemaphoreSlim _rateCallSignal = new(0);

        public Task<IReadOnlyList<CurrencyDto>> GetCurrenciesAsync(CancellationToken cancellationToken)
        {
            CurrencyCalls++;
            if (CurrencyException is not null)
            {
                throw CurrencyException;
            }

            return Task.FromResult(Rates);
        }

        public async Task<RatesResponse> GetRatesAsync(DateOnly date, CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref _rateCalls);
            RequestedDates.Enqueue(date);
            _rateCallSignal.Release();
            if (BlockSecondRatesCall && call == 2)
            {
                SecondCallStarted.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    SecondCallCancelled.TrySetResult();
                    throw;
                }
            }

            if (RateException is not null)
            {
                throw RateException;
            }

            return new RatesResponse(date, ActualDate ?? date, ActualDate.HasValue, Rates);
        }

        public async Task WaitForRateCallsAsync(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await _rateCallSignal.WaitAsync(TimeSpan.FromSeconds(2));
            }
        }
    }

    private sealed class FakeStateStore : IConverterStateStore
    {
        public ConverterState? State { get; set; }
        public ConverterState? Load() => State;
        public void Save(ConverterState state) => State = state;
    }
}
