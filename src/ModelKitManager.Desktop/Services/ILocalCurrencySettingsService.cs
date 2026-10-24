using ModelKitManager.Desktop.Configuration;

namespace ModelKitManager.Desktop.Services;

public interface ILocalCurrencySettingsService
{
    IReadOnlyList<LocalCurrencyOption> AvailableCurrencies { get; }

    string CurrentCurrencyCode { get; }

    event EventHandler<LocalCurrencyChangedEventArgs>? LocalCurrencyChanged;

    SettingsPersistenceResult ApplyLocalCurrency(string currencyCode);
}
