using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Currencies;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Services;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class SettingsViewModel : PageViewModelBase
{
    public string ConversionRateDescription => ExchangeRateSource.Description;
    public string CachedRatesDescription => _settings.CachedExchangeRates is { } rates
        ? $"Fetched: {rates.RetrievedAt.ToLocalTime():g}. Cache expires: {(rates.RetrievedAt + ExchangeRateSource.CacheDuration).ToLocalTime():g}. Rates updated: {rates.UpdatedAt?.ToLocalTime():g}."
        : "No cached rates yet. Recalculate currencies in an editor to fetch rates.";
    public string CachedRateValues => _settings.CachedExchangeRates is { } rates
        ? "1 USD = " + string.Join(" = ", ExchangeRateSource.SupportedCurrencyCodes.Where(code => code != "USD")
            .Select(code => $"{rates.Rates[code]:0.######} {code}"))
        : string.Empty;
    private readonly IApplicationThemeService _themeService;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;
    private readonly DesktopSettingsStore _settings;
    private bool _synchronizing;

    public string PersistenceMessage => _settings.Result.Message;
    public bool CanRetryPersistence => _settings.CanRetry;
    public bool HasUnsavedPreferences => _settings.HasPendingChanges;

    [ObservableProperty]
    private SettingsSection? requestedSection;

    [ObservableProperty]
    private ThemeOptionViewModel? selectedTheme;

    [ObservableProperty]
    private LocalCurrencyOptionViewModel? selectedLocalCurrency;

    public SettingsViewModel(
        IApplicationThemeService themeService,
        ILocalCurrencySettingsService localCurrencySettings,
        DesktopSettingsStore settings)
        : base("Settings", "Appearance and currency preferences")
    {
        _themeService = themeService;
        _localCurrencySettings = localCurrencySettings;
        _settings = settings;
        _settings.Changed += OnSettingsChanged;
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
        if (value is not null && !_synchronizing)
        {
            _themeService.ApplyTheme(value.Theme);
        }
    }

    partial void OnSelectedLocalCurrencyChanged(LocalCurrencyOptionViewModel? value)
    {
        if (value is not null && !_synchronizing)
        {
            _localCurrencySettings.ApplyLocalCurrency(value.Code);
        }
    }

    [RelayCommand(CanExecute = nameof(CanRetryPersistence))]
    private void RetryPersistence() => _settings.Retry();

    private void OnSettingsChanged(object? sender, EventArgs args)
    {
        _synchronizing = true;
        try
        {
            SelectedTheme = Themes.FirstOrDefault(theme => theme.Theme == _themeService.CurrentTheme);
            SelectedLocalCurrency = FindLocalCurrency(_localCurrencySettings.CurrentCurrencyCode);
        }
        finally { _synchronizing = false; }
        OnPropertyChanged(nameof(PersistenceMessage));
        OnPropertyChanged(nameof(CanRetryPersistence));
        OnPropertyChanged(nameof(HasUnsavedPreferences));
        OnPropertyChanged(nameof(CachedRatesDescription));
        OnPropertyChanged(nameof(CachedRateValues));
        RetryPersistenceCommand.NotifyCanExecuteChanged();
    }

    private LocalCurrencyOptionViewModel? FindLocalCurrency(string currencyCode)
    {
        return LocalCurrencies.FirstOrDefault(
            currency => string.Equals(currency.Code, currencyCode, StringComparison.Ordinal));
    }
}
