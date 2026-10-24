using ModelKitManager.Desktop.Configuration;

namespace ModelKitManager.Desktop.Services;

public interface IApplicationThemeService
{
    IReadOnlyList<ApplicationThemeOption> AvailableThemes { get; }

    ApplicationTheme CurrentTheme { get; }

    void ApplyConfiguredTheme();

    SettingsPersistenceResult ApplyTheme(ApplicationTheme theme);
}
