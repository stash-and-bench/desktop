using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Desktop.Views;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    private static void VerifySettingsNavigation()
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var settings = fixture.Services.GetRequiredService<SettingsViewModel>();
        var shell = new MainWindow(ActivatorUtilities.CreateInstance<MainWindowViewModel>(fixture.Services))
        {
            Width = 1180, Height = 760, Opacity = 0, ShowActivated = false, ShowInTaskbar = false
        };
        // The shared STA application loads resources without starting the production application.
        shell.DataTemplates.Add(new FuncDataTemplate<SettingsViewModel>((_, _) => new SettingsPage()));
        try
        {
            shell.Show();
            Layout();
            var pane = shell.FindControl<SplitView>("NavigationSplitView")!;
            var toggle = shell.FindControl<ToggleButton>("SettingsNavigationToggle")!;
            var items = shell.FindControl<ListBox>("SettingsNavigationItems")!;
            Assert.True(toggle.IsEffectivelyVisible);
            Assert.False(items.IsEffectivelyVisible);
            var previousPage = navigation.CurrentPage;
            Toggle();
            Assert.Same(previousPage, navigation.CurrentPage);
            Assert.True(items.IsEffectivelyVisible);
            Assert.Equal(new[] { "Themes", "Local currency", "Preference storage" },
                navigation.SettingsItems.Select(item => item.Label));

            Select(NavigationPageKey.Settings, "ThemeSelector");
            Select(NavigationPageKey.SettingsCurrency, "LocalCurrencySelector");
            Select(NavigationPageKey.SettingsStorage, "PreferenceStorageSection");
            Toggle();
            Assert.False(items.IsEffectivelyVisible);
            Assert.Same(settings, navigation.CurrentPage);
            Toggle();

            Assert.True(navigation.OpenKitAsync(1).GetAwaiter().GetResult());
            var editor = fixture.Services.GetRequiredService<KitEditViewModel>();
            editor.Notes = "Keep this draft when settings navigation is declined.";
            fixture.Dialogs.Choice = UnsavedChangesChoice.Stay;
            items.SelectedItem = navigation.SettingsItems[0];
            Layout();
            Assert.Same(editor, navigation.CurrentPage);
            Assert.True(editor.IsDirty);
            Assert.Null(navigation.SelectedSettingsItem);
            Assert.Null(items.SelectedItem);
            Assert.Equal(NavigationPageKey.AddKit, navigation.SelectedPrimaryItem!.PageKey);
            fixture.Dialogs.Choice = UnsavedChangesChoice.Discard;
            Select(NavigationPageKey.Settings, "ThemeSelector");

            shell.Width = 640;
            shell.Height = 480;
            Layout();
            Assert.False(pane.IsPaneOpen);
            Assert.True(toggle.IsEffectivelyVisible);
            Toggle(); // The compact Settings icon opens both the pane and its children.
            Assert.True(pane.IsPaneOpen);
            Assert.True(navigation.IsSettingsExpanded);
            Assert.True(items.IsEffectivelyVisible);
            Capture("settings-navigation-compact.png");
            var bottom = items.TranslatePoint(new Point(0, items.Bounds.Height), shell)!.Value.Y;
            Assert.InRange(bottom, 1, shell.Bounds.Height);
            Assert.InRange(items.Bounds.Width, 180, 224);
            Select(NavigationPageKey.SettingsCurrency, "LocalCurrencySelector");
            Assert.False(pane.IsPaneOpen);
            Capture("settings-navigation-currency.png");
            Toggle();
            Assert.True(pane.IsPaneOpen);
            Select(NavigationPageKey.SettingsStorage, "PreferenceStorageSection");
            Assert.False(pane.IsPaneOpen);

            shell.Width = 1180;
            shell.Height = 760;
            Layout();
            Select(NavigationPageKey.Settings, "ThemeSelector");
            Capture("settings-navigation-desktop.png");

            void Select(NavigationPageKey key, string targetName)
            {
                items.SelectedItem = navigation.SettingsItems.Single(item => item.PageKey == key);
                Layout();
                Assert.Same(settings, navigation.CurrentPage);
                Assert.Equal(key, navigation.SelectedSettingsItem!.PageKey);
                Assert.Same(navigation.SelectedSettingsItem, items.SelectedItem);
                var page = Assert.Single(shell.GetVisualDescendants().OfType<SettingsPage>());
                Assert.True(page.FindControl<Control>(targetName)!.IsFocused);
            }

            void Toggle()
            {
                toggle.Focus();
                SendKey(toggle, Key.Space);
                toggle.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Space });
                Layout();
            }

            void Layout()
            {
                Dispatcher.UIThread.RunJobs();
                shell.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
            }

            void Capture(string name)
            {
                // Match the manual screenshot fixture: let native pane and
                // selection animations finish before inspecting rendered layout.
                var settling = System.Diagnostics.Stopwatch.StartNew();
                while (settling.ElapsedMilliseconds < 300)
                {
                    Layout();
                    Thread.Sleep(10);
                }
                Layout();
                var content = (Control)shell.Content!;
                using var bitmap = new RenderTargetBitmap(
                    new PixelSize((int)content.Bounds.Width, (int)content.Bounds.Height), new Vector(96, 96));
                bitmap.Render(content);
                bitmap.Save(Path.Combine(AppContext.BaseDirectory, name), PngBitmapEncoderOptions.Default);
            }
        }
        finally
        {
            shell.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
