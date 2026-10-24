using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using StashAndBench.Application.Currencies;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Controls;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Desktop.Views;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    private static void VerifySettingsThemeSwitches()
    {
        using var location = new DesktopSettingsTests.SettingsLocation();
        var files = new DesktopSettingsTests.FaultFiles();
        var store = new DesktopSettingsStore(location.Path, files);
        var themes = new ApplicationThemeService(store);
        var currency = new LocalCurrencySettingsService(DesktopCurrencyConfiguration.Load(store), store);
        Assert.True(currency.ApplyLocalCurrency("UAH").IsSaved);
        var settings = new SettingsViewModel(themes, currency, store);
        var page = new SettingsPage { DataContext = settings };
        var memo = new MarkdownMemoViewer { Markdown = "**Bold** *italic* `theme code` [link](https://example.com)" };
        var input = new TextBox { Text = "Validation and keyboard focus", Classes = { "form-input" } };
        DataValidationErrors.SetErrors(input, new[] { "Example validation feedback" });
        var disabled = new Button { Content = "Disabled", IsEnabled = false };
        var flyoutContent = new TextBlock { Text = "Theme flyout" };
        var flyout = new Flyout { Content = flyoutContent };
        var anchor = new Button { Content = "Flyout", Flyout = flyout };
        var grid = new DataGrid
        {
            ItemsSource = new[] { new { Name = "Selected row" }, new { Name = "Other row" } },
            AutoGenerateColumns = true, SelectedIndex = 0, Height = 100
        };
        var gallery = new StackPanel { Spacing = 8, Children = { page, input, disabled, anchor, grid, memo } };
        var surface = new Border { Child = gallery };
        surface.Bind(Border.BackgroundProperty, surface.GetResourceObservable("AppMainPaneBackgroundBrush"));
        var shell = new MainWindow
        {
            Title = "Isolated theme verification", Width = 1180, Height = 1050,
            Opacity = 0, ShowInTaskbar = false, ShowActivated = false,
            DataContext = new
            {
                ApplicationTitle = "Isolated theme verification", IsNormalWorkEnabled = true,
                ShowDatabaseOperation = false, DatabasePath = location.Path
            }
        };
        shell.FindControl<SplitView>("NavigationSplitView")!.Content = new ScrollViewer { Content = surface };
        var dialog = new MessageDialogWindow("Theme verification", "Dialog surface and safe focus", "Continue", "Cancel", false, false)
        { Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
        var app = Avalonia.Application.Current!;
        var custom = app.Resources.ThemeDictionaries[AppThemeVariants.BootstrapDark];
        var keys = ((IResourceDictionary)custom).Keys.OfType<string>()
            .Concat(new[] { "FlyoutPresenterBackground", "FlyoutBorderThemeBrush", "CheckBoxCheckBackgroundFillCheckedPointerOver",
                "CheckBoxCheckGlyphForegroundCheckedPointerOver", "ComboBoxItemBackgroundSelectedPointerOver", "TextControlForegroundFocused",
                "SystemControlFocusVisualPrimaryBrush", "SystemControlFocusVisualSecondaryBrush",
                "DataGridRowSelectedBackgroundBrush", "DataGridRowSelectedHoveredBackgroundBrush", "DataGridCellFocusVisualPrimaryBrush", "TextControlPlaceholderOpacity" })
            .Distinct()
            .ToArray();
        var snapshots = new Dictionary<ApplicationTheme, Dictionary<string, string>>();
        try
        {
            shell.Show();
            dialog.Show(shell);
            Layout();
            foreach (var theme in Enum.GetValues<ApplicationTheme>())
            {
                Assert.True(themes.ApplyTheme(theme).IsSaved);
                Layout();
                snapshots[theme] = Snapshot();
                if ((int)theme >= 5) VerifyCollectionContrast(theme);
            }

            // An unordered pair's round trip exercises both directed transitions.
            // Avoid repeating the same edges in the reverse pair.
            foreach (var from in Enum.GetValues<ApplicationTheme>())
            foreach (var to in Enum.GetValues<ApplicationTheme>())
            {
                if (from >= to) continue;
                SwitchAndVerify(from);
                SwitchAndVerify(to);
                SwitchAndVerify(from);
            }
            foreach (var theme in Enum.GetValues<ApplicationTheme>())
            {
                SwitchAndVerify(theme);
                SwitchAndVerify(theme);
            }

            foreach (var theme in Enum.GetValues<ApplicationTheme>())
            {
                themes.ApplyTheme(theme);
                var bytes = File.ReadAllBytes(location.Path);
                // Recreate the startup settings/configuration/services; never call the active composition root.
                var restoredStore = new DesktopSettingsStore(location.Path);
                var restoredTheme = new ApplicationThemeService(restoredStore);
                var restoredOptions = DesktopCurrencyConfiguration.Load(restoredStore);
                Assert.Equal(theme, restoredTheme.CurrentTheme);
                Assert.Equal("UAH", restoredOptions.LocalCurrency);
                themes.ApplyTheme(theme == ApplicationTheme.Light ? ApplicationTheme.Dark : ApplicationTheme.Light);
                var beforeStartup = File.ReadAllBytes(location.Path);
                restoredTheme.ApplyConfiguredTheme();
                Layout();
                VerifySnapshot(theme);
                Assert.Equal(theme, restoredTheme.CurrentTheme);
                Assert.Equal(beforeStartup, File.ReadAllBytes(location.Path));
                // Applying configured settings is read-only, even with writes denied.
                Assert.True(restoredStore.Result.Status == SettingsPersistenceStatus.Loaded);
                Assert.Equal("UAH", new DesktopSettingsStore(location.Path).ConfiguredLocalCurrency);
                restoredStore = new DesktopSettingsStore(location.Path, new DesktopSettingsTests.FaultFiles { FailureStage = "create" });
                new ApplicationThemeService(restoredStore).ApplyConfiguredTheme();
                Assert.Equal(SettingsPersistenceStatus.Loaded, restoredStore.Result.Status);
                // Restore the on-disk startup fixture for the next iteration.
                File.WriteAllBytes(location.Path, bytes);
            }

            themes.ApplyTheme(ApplicationTheme.BootstrapDark);
            var deniedFiles = new DesktopSettingsTests.FaultFiles { DenyRead = true };
            var deniedStore = new DesktopSettingsStore(location.Path, deniedFiles);
            var deniedTheme = new ApplicationThemeService(deniedStore);
            var deniedCurrency = new LocalCurrencySettingsService(DesktopCurrencyConfiguration.Load(deniedStore), deniedStore);
            var deniedSettings = new SettingsViewModel(deniedTheme, deniedCurrency, deniedStore);
            deniedTheme.ApplyConfiguredTheme();
            Assert.Equal(ThemeVariant.Light, shell.ActualThemeVariant);
            Assert.True(deniedSettings.CanRetryPersistence);
            var beforeReadRetry = File.ReadAllBytes(location.Path);
            deniedFiles.DenyRead = false;
            deniedSettings.RetryPersistenceCommand.Execute(null);
            Layout();
            Assert.Equal(ApplicationTheme.BootstrapDark, deniedSettings.SelectedTheme?.Theme);
            Assert.Equal(AppThemeVariants.BootstrapDark, shell.ActualThemeVariant);
            Assert.Equal("UAH", deniedSettings.SelectedLocalCurrency?.Code);
            Assert.False(deniedSettings.CanRetryPersistence);
            Assert.Equal(beforeReadRetry, File.ReadAllBytes(location.Path));

            themes.ApplyTheme(ApplicationTheme.Light);
            files.FailureStage = "commit";
            settings.SelectedTheme = settings.Themes.Single(item => item.Theme == ApplicationTheme.BootstrapDark);
            Layout();
            Assert.Equal(ApplicationTheme.BootstrapDark, themes.CurrentTheme);
            Assert.Equal(AppThemeVariants.BootstrapDark, shell.ActualThemeVariant);
            Assert.True(settings.HasUnsavedPreferences);
            Assert.Contains("this session", settings.PersistenceMessage);
            Assert.Equal(ApplicationTheme.Light, new DesktopSettingsStore(location.Path).ConfiguredTheme);
            var retry = page.GetVisualDescendants().OfType<Button>().Single(button => button.Command == settings.RetryPersistenceCommand);
            Assert.True(retry.IsVisible);
            Assert.True(retry.IsEnabled);
            RenderPreview("settings-unsaved.png");
            files.FailureStage = null;
            retry.Command!.Execute(null);
            Layout();
            Assert.False(settings.HasUnsavedPreferences);
            Assert.False(retry.IsVisible);
            Assert.Equal(ApplicationTheme.BootstrapDark, new DesktopSettingsStore(location.Path).ConfiguredTheme);

            Assert.Contains("No cached rates", settings.CachedRatesDescription);
            var rateClock = new TestTimeProvider();
            var rateSnapshot = new ExchangeRates
            {
                BaseCurrencyCode = "USD", Rates = MockExchangeRateProvider.KnownRates,
                RetrievedAt = rateClock.GetUtcNow(), UpdatedAt = rateClock.GetUtcNow().AddHours(-12)
            };
            Assert.True(store.SaveExchangeRates(rateSnapshot).IsSaved);
            Layout();
            Assert.Contains("Cache expires:", settings.CachedRatesDescription);
            Assert.Contains("41 UAH", settings.CachedRateValues);
            Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == settings.CachedRateValues);
            var sourceLink = page.GetVisualDescendants().OfType<HyperlinkButton>()
                .Single(link => Equals(link.Content, "Rates By Exchange Rate API"));
            Assert.Equal(new Uri(ExchangeRateSource.ProviderUrl), sourceLink.NavigateUri);
            RenderPreview("settings-cached-rates.png");

            foreach (var theme in Enum.GetValues<ApplicationTheme>())
            {
                themes.ApplyTheme(theme);
                Layout();
                RenderPreview($"settings-{theme}.png");
            }
        }
        finally
        {
            flyout.Hide();
            dialog.Close();
            shell.Close();
            themes.ApplyTheme(ApplicationTheme.Light);
        }

        void SwitchAndVerify(ApplicationTheme theme)
        {
            if (!flyout.IsOpen) flyout.ShowAt(anchor);
            var choice = settings.Themes.Single(item => item.Theme == theme);
            // Same selection is also a supported retry path at the service boundary.
            if (ReferenceEquals(settings.SelectedTheme, choice)) Assert.True(themes.ApplyTheme(theme).IsSaved);
            else settings.SelectedTheme = choice;
            Assert.True(store.Result.IsSaved);
            Layout();
            VerifySnapshot(theme);
            var expectedVariant = theme switch
            {
                ApplicationTheme.BootstrapDark => AppThemeVariants.BootstrapDark,
                ApplicationTheme.Dark or ApplicationTheme.JadeCircuit or ApplicationTheme.OchreCarbon
                    or ApplicationTheme.CrimsonOrbit or ApplicationTheme.MidnightHarbor => ThemeVariant.Dark,
                _ => ThemeVariant.Light
            };
            Assert.Equal(expectedVariant, shell.ActualThemeVariant);
            Assert.Equal(expectedVariant, input.ActualThemeVariant);
            Assert.Equal(expectedVariant, grid.ActualThemeVariant);
            Assert.Equal(expectedVariant, dialog.ActualThemeVariant);
            Assert.True(DataValidationErrors.GetHasErrors(input));
            Assert.False(disabled.IsEnabled);
            Assert.NotNull(grid.SelectedItem);
            Assert.True(input.Focusable);
            Assert.True(anchor.Focusable);
            input.Focus();
            Assert.True(input.IsFocused);
            Assert.True(memo.TryFindResource("InlineCodeBackgroundBrush", expectedVariant, out var background));
            var code = Assert.Single(memo.GetLogicalDescendants().OfType<Run>(), run => run.Text == "theme code");
            Assert.Equal(((SolidColorBrush)background!).Color, Assert.IsType<SolidColorBrush>(code.Background).Color);
            Assert.Equal(theme, new DesktopSettingsStore(location.Path).ConfiguredTheme);
            Assert.Equal("UAH", new DesktopSettingsStore(location.Path).ConfiguredLocalCurrency);
            Assert.Equal(expectedVariant, flyoutContent.ActualThemeVariant);
        }

        void Layout()
        {
            shell.UpdateLayout();
            dialog.UpdateLayout();
        }

        void RenderPreview(string name)
        {
            using var bitmap = new RenderTargetBitmap(new PixelSize(1180, 1050), new Vector(96, 96));
            bitmap.Render((Visual)shell.Content!);
            bitmap.Save(Path.Combine(AppContext.BaseDirectory, name), PngBitmapEncoderOptions.Default);
        }

        Dictionary<string, string> Snapshot()
        {
            var snapshot = new Dictionary<string, string>();
            foreach (var key in keys)
            {
                if (!app.TryFindResource(key, app.ActualThemeVariant, out var value)) continue;
                snapshot[key] = value is SolidColorBrush brush ? brush.Color.ToString() : value!.ToString()!;
            }
            return snapshot;
        }

        void VerifySnapshot(ApplicationTheme theme)
        {
            var actual = Snapshot();
            foreach (var (key, value) in snapshots[theme])
                Assert.True(actual.GetValueOrDefault(key) == value, $"{theme}: resource {key} did not return to {value}.");
            if ((int)theme < 5)
            {
                Assert.Equal(Color.Parse(theme == ApplicationTheme.BootstrapDark ? "#2B3035" : theme == ApplicationTheme.Dark ? "#2B2B2B" : "#FFFFFF"), Color.Parse(actual["SurfaceBrush"]));
                Assert.False(app.Resources.ContainsKey("ButtonBackground"));
                Assert.False(app.Resources.ContainsKey("SystemAccentColor"));
                Assert.False(app.Resources.ContainsKey("TextControlPlaceholderOpacity"));
            }
            else
            {
                Assert.Equal(actual["InputBackgroundBrush"], actual["TextControlBackground"]);
                Assert.Equal(actual["AccentBrush"], actual["CheckBoxCheckBackgroundFillChecked"]);
                Assert.Equal(actual["AccentHoverBrush"], actual["CheckBoxCheckBackgroundFillCheckedPointerOver"]);
                Assert.Equal(actual["AccentForegroundBrush"], actual["CheckBoxCheckGlyphForegroundCheckedPointerOver"]);
                Assert.Equal(actual["SelectionBrush"], actual["ComboBoxItemBackgroundSelectedPointerOver"]);
                Assert.Equal(actual["SelectionBrush"], actual["DataGridRowSelectedBackgroundBrush"]);
                Assert.Equal(actual["SelectionBrush"], actual["DataGridRowSelectedHoveredBackgroundBrush"]);
                Assert.Equal("1", actual["TextControlPlaceholderOpacity"]);
            }
            Assert.Equal(theme == ApplicationTheme.BootstrapDark ? "36" : "34", actual["ControlMinHeight"]);
        }
    }
}
