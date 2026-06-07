using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class SettingsViewModel : PageViewModelBase
{
    private readonly IApplicationThemeService _themeService;

    [ObservableProperty]
    private ThemeOptionViewModel? selectedTheme;

    public SettingsViewModel(IApplicationThemeService themeService)
        : base("Settings", "Appearance preferences")
    {
        _themeService = themeService;
        Themes = new ObservableCollection<ThemeOptionViewModel>(
            _themeService.AvailableThemes.Select(option => new ThemeOptionViewModel(option)));

        selectedTheme = Themes.FirstOrDefault(theme => theme.Theme == _themeService.CurrentTheme)
            ?? Themes.FirstOrDefault();
    }

    public ObservableCollection<ThemeOptionViewModel> Themes { get; }

    partial void OnSelectedThemeChanged(ThemeOptionViewModel? value)
    {
        if (value is not null)
        {
            _themeService.ApplyTheme(value.Theme);
        }
    }
}
