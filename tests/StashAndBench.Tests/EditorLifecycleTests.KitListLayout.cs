using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Desktop.Views;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    private static void VerifyKitNameColumnWidth()
    {
        using var location = new DesktopSettingsTests.SettingsLocation();
        using var fixture = new Fixture();
        var store = new DesktopSettingsStore(location.Path);
        var viewModel = ActivatorUtilities.CreateInstance<KitsListViewModel>(fixture.Services, store);
        viewModel.InitializeAsync().GetAwaiter().GetResult();
        var page = new KitsPage { DataContext = viewModel };
        var window = new Window
        {
            Content = page, Width = 1200, Height = 800, Opacity = 0,
            ShowActivated = false, ShowInTaskbar = false
        };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var grid = page.FindControl<DataGrid>("KitsGrid")!;
            var name = grid.Columns[0];
            Assert.Equal(100, name.MinWidth);
            Assert.Equal(600, name.MaxWidth);
            Assert.Equal(220, name.ActualWidth);
            Assert.False(File.Exists(location.Path)); // Restoring defaults never writes settings.

            name.Width = new DataGridLength(380);
            Assert.False(File.Exists(location.Path)); // Do not flush settings on every drag update.
            ReleasePointer();
            Assert.Equal(380, new DesktopSettingsStore(location.Path).ConfiguredKitNameColumnWidth);

            foreach (var (requested, expected) in new[] { (5000d, 600d), (30d, 100d) })
            {
                name.Width = new DataGridLength(requested);
                Assert.Equal(expected, name.ActualWidth);
                ReleasePointer();
                Assert.Equal(expected, new DesktopSettingsStore(location.Path).ConfiguredKitNameColumnWidth);
            }

            name.Width = new DataGridLength(417.5);
            window.Content = null; // Leaving during a resize still saves the last width.
            var restarted = new DesktopSettingsStore(location.Path);
            Assert.Equal(417.5, restarted.ConfiguredKitNameColumnWidth);
            var restoredViewModel = ActivatorUtilities.CreateInstance<KitsListViewModel>(fixture.Services, restarted);
            restoredViewModel.InitializeAsync().GetAwaiter().GetResult();
            var restoredPage = new KitsPage { DataContext = restoredViewModel };
            window.Content = restoredPage;
            window.Width = 640;
            Dispatcher.UIThread.RunJobs();
            restoredPage.Measure(new Size(640, 800));
            restoredPage.Arrange(new Rect(0, 0, 640, 800));
            var restoredName = restoredPage.FindControl<DataGrid>("KitsGrid")!.Columns[0];
            Assert.Equal(417.5, restoredName.ActualWidth);
            restoredViewModel.RefreshCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            Assert.Equal(417.5, restoredName.ActualWidth);
            using var bitmap = new RenderTargetBitmap(new PixelSize(640, 800), new Vector(96, 96));
            bitmap.Render(restoredPage);
            bitmap.Save(Path.Combine(AppContext.BaseDirectory, "kits-column-width.png"), PngBitmapEncoderOptions.Default);

            void ReleasePointer()
            {
                var release = new PointerReleasedEventArgs(grid, new Pointer(42, PointerType.Mouse, true), window,
                    new Point(), 0, new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
                    KeyModifiers.None, MouseButton.Left) { Handled = true };
                grid.RaiseEvent(release);
            }
        }
        finally { window.Close(); }
    }
}
