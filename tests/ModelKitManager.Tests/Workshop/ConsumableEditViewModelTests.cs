using ModelKitManager.Application.Currencies;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Tests.Workshop;

public sealed class ConsumableEditViewModelTests
{
    [Fact]
    public void TrackingModeSwitching_PreservesInactiveValues()
    {
        var viewModel = new ConsumableEditViewModel(
            null!,
            null!,
            null!,
            null!,
            null!,
            new CurrencyOptions(),
            new StubLocalCurrencySettingsService())
        {
            CurrentQuantityText = "12",
            MinimumQuantityText = "3",
            TargetQuantityText = "20",
            PackageSizeText = "50"
        };
        viewModel.SelectedQuantityUnit = viewModel.QuantityUnits.First(
            unit => unit.QuantityUnit == ConsumableQuantityUnit.Pieces);
        viewModel.SelectedApproximateLevel = viewModel.ApproximateLevels.First(
            level =>
                level.ApproximateLevel == ConsumableApproximateLevel.Half);

        viewModel.SelectedTrackingMode = viewModel.TrackingModes.First(
            mode =>
                mode.TrackingMode == ConsumableTrackingMode.ExactQuantity);
        Assert.True(viewModel.IsExactQuantity);

        viewModel.SelectedTrackingMode = viewModel.TrackingModes.First(
            mode =>
                mode.TrackingMode == ConsumableTrackingMode.ApproximateLevel);
        Assert.True(viewModel.IsApproximateLevel);

        viewModel.SelectedTrackingMode = viewModel.TrackingModes.First(
            mode =>
                mode.TrackingMode == ConsumableTrackingMode.NotTracked);

        Assert.True(viewModel.IsNotTracked);
        Assert.Equal("12", viewModel.CurrentQuantityText);
        Assert.Equal("3", viewModel.MinimumQuantityText);
        Assert.Equal("20", viewModel.TargetQuantityText);
        Assert.Equal("50", viewModel.PackageSizeText);
        Assert.Equal(
            ConsumableQuantityUnit.Pieces,
            viewModel.SelectedQuantityUnit.QuantityUnit);
        Assert.Equal(
            ConsumableApproximateLevel.Half,
            viewModel.SelectedApproximateLevel.ApproximateLevel);
    }

    private sealed class StubLocalCurrencySettingsService
        : ILocalCurrencySettingsService
    {
        public IReadOnlyList<LocalCurrencyOption> AvailableCurrencies => [];

        public string CurrentCurrencyCode => "UAH";

        public event EventHandler<LocalCurrencyChangedEventArgs>?
            LocalCurrencyChanged;

        public void ApplyLocalCurrency(string currencyCode)
        {
            LocalCurrencyChanged?.Invoke(
                this,
                new LocalCurrencyChangedEventArgs(
                    CurrentCurrencyCode,
                    currencyCode));
        }
    }
}
