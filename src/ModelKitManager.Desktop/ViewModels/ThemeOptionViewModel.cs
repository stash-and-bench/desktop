using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed class ThemeOptionViewModel
{
    public ThemeOptionViewModel(ApplicationThemeOption option)
    {
        Theme = option.Theme;
        Name = option.Name;
        Description = option.Description;
    }

    public ApplicationTheme Theme { get; }

    public string Name { get; }

    public string Description { get; }
}
