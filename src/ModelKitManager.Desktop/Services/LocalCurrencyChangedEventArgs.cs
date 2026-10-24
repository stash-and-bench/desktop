namespace ModelKitManager.Desktop.Services;

public sealed class LocalCurrencyChangedEventArgs : EventArgs
{
    public LocalCurrencyChangedEventArgs(
        string previousCurrencyCode,
        string currentCurrencyCode)
    {
        PreviousCurrencyCode = previousCurrencyCode;
        CurrentCurrencyCode = currentCurrencyCode;
    }

    public string PreviousCurrencyCode { get; }

    public string CurrentCurrencyCode { get; }
}
