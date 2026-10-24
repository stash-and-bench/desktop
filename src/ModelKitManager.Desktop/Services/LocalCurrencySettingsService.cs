using ModelKitManager.Application.Currencies;
using ModelKitManager.Desktop.Configuration;

namespace ModelKitManager.Desktop.Services;

public sealed class LocalCurrencySettingsService : ILocalCurrencySettingsService
{
    private static readonly LocalCurrencyOption[] KnownCurrencies =
    [
        new("UAH", "Ukrainian hryvnia"),
        new("PLN", "Polish zloty"),
        new("DKK", "Danish krone"),
        new("GBP", "British pound"),
        new("CAD", "Canadian dollar"),
        new("JPY", "Japanese yen"),
        new("USD", "US dollar"),
        new("EUR", "Euro")
    ];

    private readonly CurrencyOptions _currencyOptions;
    private readonly DesktopSettingsStore _settings;
    private readonly string _defaultCurrency;

    public LocalCurrencySettingsService(CurrencyOptions currencyOptions, string? settingsPath = null)
        : this(currencyOptions, new DesktopSettingsStore(settingsPath)) { }

    public LocalCurrencySettingsService(CurrencyOptions currencyOptions, DesktopSettingsStore settings)
    {
        _currencyOptions = currencyOptions;
        _settings = settings;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
        _defaultCurrency = _currencyOptions.LocalCurrency;

        AvailableCurrencies = KnownCurrencies;
        _settings.Reloaded += (_, _) => ApplyCurrency(_settings.ConfiguredLocalCurrency ?? _defaultCurrency);
    }

    public IReadOnlyList<LocalCurrencyOption> AvailableCurrencies { get; }

    public string CurrentCurrencyCode => _currencyOptions.LocalCurrency;

    public event EventHandler<LocalCurrencyChangedEventArgs>? LocalCurrencyChanged;

    public SettingsPersistenceResult ApplyLocalCurrency(string currencyCode)
    {
        var selectedCurrency = AvailableCurrencies.FirstOrDefault(
            currency => string.Equals(currency.Code, currencyCode, StringComparison.OrdinalIgnoreCase));
        if (selectedCurrency is null)
        {
            throw new InvalidOperationException("Selected local currency is not available.");
        }

        ApplyCurrency(selectedCurrency.Code);
        // Retrying an unchanged selection must still attempt persistence after a failure.
        return _settings.SaveLocalCurrency(_currencyOptions.LocalCurrency);
    }

    private void ApplyCurrency(string currencyCode)
    {
        var previousCurrencyCode = _currencyOptions.LocalCurrency;
        DesktopCurrencyConfiguration.ApplyLocalCurrency(_currencyOptions, currencyCode);

        if (string.Equals(previousCurrencyCode, _currencyOptions.LocalCurrency, StringComparison.Ordinal))
        {
            return;
        }

        LocalCurrencyChanged?.Invoke(
            this,
            new LocalCurrencyChangedEventArgs(previousCurrencyCode, _currencyOptions.LocalCurrency));
    }
}
