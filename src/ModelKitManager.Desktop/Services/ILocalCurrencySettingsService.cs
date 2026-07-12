namespace ModelKitManager.Desktop.Services;

public interface ILocalCurrencySettingsService
{
    IReadOnlyList<LocalCurrencyOption> AvailableCurrencies { get; }

    string CurrentCurrencyCode { get; }

    event EventHandler<LocalCurrencyChangedEventArgs>? LocalCurrencyChanged;

    void ApplyLocalCurrency(string currencyCode);
}
