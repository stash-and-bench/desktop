using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Raw;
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
            Width = 1180, Height = 800, Opacity = 0, ShowActivated = false, ShowInTaskbar = false
        };
        // The shared STA application loads resources without starting the production application.
        shell.DataTemplates.Add(new FuncDataTemplate<SettingsViewModel>((_, _) => new SettingsPage()));
        try
        {
            shell.Show();
            Layout();
            var pane = shell.FindControl<SplitView>("NavigationSplitView")!;
            var items = shell.FindControl<ListBox>("SettingsNavigationItems")!;
            Assert.True(items.IsEffectivelyVisible);
            var settingsItem = Assert.Single(navigation.SettingsItems);
            Assert.Equal("Settings", settingsItem.Label);
            Assert.Equal(NavigationPageKey.Settings, settingsItem.PageKey);
            Assert.Empty(items.GetVisualAncestors().OfType<ScrollViewer>());
            Select();
            AssertPinned();
            Capture("settings-navigation-desktop.png");

            Assert.True(navigation.OpenKitAsync(1).GetAwaiter().GetResult());
            var editor = fixture.Services.GetRequiredService<KitEditViewModel>();
            editor.Notes = "Keep this draft when settings navigation is declined.";
            fixture.Dialogs.Choice = UnsavedChangesChoice.Stay;
            items.SelectedItem = settingsItem;
            Layout();
            Assert.Same(editor, navigation.CurrentPage);
            Assert.True(editor.IsDirty);
            Assert.Null(navigation.SelectedSettingsItem);
            Assert.Null(items.SelectedItem);
            Assert.Equal(NavigationPageKey.AddKit, navigation.SelectedPrimaryItem!.PageKey);
            fixture.Dialogs.Choice = UnsavedChangesChoice.Discard;
            Select();

            shell.Width = 640;
            Layout();
            Assert.False(pane.IsPaneOpen);
            Assert.True(items.IsEffectivelyVisible);
            AssertPinned();
            var gear = Assert.Single(items.GetVisualDescendants().OfType<PathIcon>());
            var gearPosition = gear.TranslatePoint(default, shell)!.Value;
            Assert.InRange(gearPosition.X, 0, pane.CompactPaneLength - gear.Bounds.Width);
            Assert.False(Assert.Single(items.GetVisualDescendants().OfType<TextBlock>()).IsVisible);

            Assert.True(navigation.NavigateToPageAsync(NavigationPageKey.Kits).GetAwaiter().GetResult());
            Layout();
            // Clicking the compact gear opens Settings without expanding the pane.
            var pointer = new Pointer(1, PointerType.Mouse, true);
            var clickPosition = gear.TranslatePoint(new Point(gear.Bounds.Width / 2, gear.Bounds.Height / 2), shell)!.Value;
            gear.RaiseEvent(new PointerPressedEventArgs(gear, pointer, shell, clickPosition, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
                KeyModifiers.None));
            gear.RaiseEvent(new PointerReleasedEventArgs(gear, pointer, shell, clickPosition, 0,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
                KeyModifiers.None, MouseButton.Left));
            Layout();
            AssertSettingsSelected();
            Assert.False(pane.IsPaneOpen);
            Capture("settings-navigation-compact.png");

            Assert.True(navigation.NavigateToPageAsync(NavigationPageKey.Kits).GetAwaiter().GetResult());
            Layout();
            pane.IsPaneOpen = true;
            Layout();
            Assert.True(pane.IsPaneOpen);
            Select();
            Assert.False(pane.IsPaneOpen);

            shell.Width = 1180;
            Layout();
            Assert.True(pane.IsPaneOpen);
            AssertSettingsSelected();
            AssertPinned();

            void Select()
            {
                items.SelectedItem = settingsItem;
                Layout();
                AssertSettingsSelected();
            }

            void AssertSettingsSelected()
            {
                Assert.Same(settings, navigation.CurrentPage);
                Assert.Same(settingsItem, navigation.SelectedSettingsItem);
                Assert.Same(settingsItem, items.SelectedItem);
                Assert.Null(navigation.SelectedPrimaryItem);
                var page = Assert.Single(shell.GetVisualDescendants().OfType<SettingsPage>());
                var links = page.GetVisualDescendants().OfType<HyperlinkButton>();
                AssertFeedbackLink("Report a bug", settings.BugReportUri);
                AssertFeedbackLink("Request a feature", new Uri("https://github.com/stash-and-bench/desktop/issues/new?template=feature_request.yml"));

                void AssertFeedbackLink(string label, Uri destination)
                {
                    var link = Assert.Single(links, item => Equals(item.Content, label));
                    Assert.Equal(destination, link.NavigateUri);
                    Assert.True(link.IsEffectivelyVisible && link.IsEffectivelyEnabled && link.Focusable);
                    var position = link.TranslatePoint(default, page)!.Value;
                    Assert.InRange(position.X, 0, page.Bounds.Width - link.Bounds.Width);
                }
            }

            void AssertPinned()
            {
                var bottom = items.TranslatePoint(new Point(0, items.Bounds.Height), shell)!.Value.Y;
                Assert.InRange(bottom, shell.Bounds.Height - 40, shell.Bounds.Height);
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
