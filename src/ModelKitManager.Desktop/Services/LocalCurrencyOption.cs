namespace ModelKitManager.Desktop.Services;

public sealed record LocalCurrencyOption(
    string Code,
    string Name)
{
    public string DisplayName => $"{Name} ({Code})";
}
