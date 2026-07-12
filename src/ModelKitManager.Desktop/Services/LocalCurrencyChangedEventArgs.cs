namespace ModelKitManager.Desktop.Services;

public sealed class LocalCurrencyChangedEventArgs(
    string previousCurrencyCode,
    string currentCurrencyCode) : EventArgs
{
    public string PreviousCurrencyCode { get; } = previousCurrencyCode;

    public string CurrentCurrencyCode { get; } = currentCurrencyCode;
}
