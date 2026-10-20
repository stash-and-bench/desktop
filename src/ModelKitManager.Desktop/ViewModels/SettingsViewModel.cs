using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class SettingsViewModel : PageViewModelBase
{
    public string ConversionRateDescription => ModelKitManager.Application.Currencies.MockExchangeRateProvider.Description;
    private readonly IApplicationThemeService _themeService;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;

    [ObservableProperty]
    private ThemeOptionViewModel? selectedTheme;

    [ObservableProperty]
    private LocalCurrencyOptionViewModel? selectedLocalCurrency;

    public SettingsViewModel(
        IApplicationThemeService themeService,
        ILocalCurrencySettingsService localCurrencySettings)
        : base("Settings", "Appearance and currency preferences")
    {
        _themeService = themeService;
        _localCurrencySettings = localCurrencySettings;
        Themes = new ObservableCollection<ThemeOptionViewModel>(
            _themeService.AvailableThemes.Select(option => new ThemeOptionViewModel(option)));
        LocalCurrencies = new ObservableCollection<LocalCurrencyOptionViewModel>(
            _localCurrencySettings.AvailableCurrencies.Select(option => new LocalCurrencyOptionViewModel(option)));

        selectedTheme = Themes.FirstOrDefault(theme => theme.Theme == _themeService.CurrentTheme)
            ?? Themes.FirstOrDefault();
        selectedLocalCurrency = FindLocalCurrency(_localCurrencySettings.CurrentCurrencyCode)
            ?? LocalCurrencies.FirstOrDefault();
    }

    public ObservableCollection<ThemeOptionViewModel> Themes { get; }

    public ObservableCollection<LocalCurrencyOptionViewModel> LocalCurrencies { get; }

    partial void OnSelectedThemeChanged(ThemeOptionViewModel? value)
    {
        if (value is not null)
        {
            _themeService.ApplyTheme(value.Theme);
        }
    }

    partial void OnSelectedLocalCurrencyChanged(LocalCurrencyOptionViewModel? value)
    {
        if (value is not null)
        {
            _localCurrencySettings.ApplyLocalCurrency(value.Code);
        }
    }

    private LocalCurrencyOptionViewModel? FindLocalCurrency(string currencyCode)
    {
        return LocalCurrencies.FirstOrDefault(
            currency => string.Equals(currency.Code, currencyCode, StringComparison.Ordinal));
    }
}
