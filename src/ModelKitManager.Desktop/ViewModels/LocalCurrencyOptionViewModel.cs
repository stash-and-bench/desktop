using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class LocalCurrencyOptionViewModel
{
    public LocalCurrencyOptionViewModel(LocalCurrencyOption option)
    {
        Code = option.Code;
        Name = option.Name;
        DisplayName = option.DisplayName;
    }

    public string Code { get; }

    public string Name { get; }

    public string DisplayName { get; }
}
