using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Controls;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Desktop.Views;
using StashAndBench.Domain.Entities;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    private static void VerifyMinimumKitListHeight()
    {
        using var fixture = new Fixture();
        using (var db = fixture.Services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext())
        {
            db.ModelKits.AddRange(Enumerable.Range(2, 3).Select(id => new ModelKit { Id = id, Name = $"Kit {id}" }));
            db.SaveChanges();
        }
        var viewModel = fixture.Services.GetRequiredService<KitsListViewModel>();
        viewModel.InitializeAsync().GetAwaiter().GetResult();
        var themes = new ApplicationThemeService(fixture.Services.GetRequiredService<DesktopSettingsStore>());
        var page = new KitsPage { DataContext = viewModel };
        var shell = new MainWindow
        {
            Opacity = 0, ShowActivated = false, ShowInTaskbar = false,
            DataContext = new
            {
                ApplicationTitle = "Isolated kit list verification", IsNormalWorkEnabled = true,
                ShowDatabaseOperation = false, CurrentPage = viewModel
            }
        };
        shell.Height = shell.MinHeight;
        shell.FindControl<Border>("PageContentBorder")!.Child = page;
        try
        {
            shell.Show();
            foreach (var theme in Enum.GetValues<ApplicationTheme>())
            {
                themes.ApplyTheme(theme);
                foreach (var width in new[] { 640, 960, 980, 1008, 1040, 1180, 1440 })
                foreach (var expanded in new[] { false, true })
                {
                    shell.Width = width;
                    page.FindControl<FilterPanel>("FilterGrid")!.IsExpanded = expanded;
                    Dispatcher.UIThread.RunJobs();
                    shell.UpdateLayout();
                    var grid = page.FindControl<DataGrid>("KitsGrid")!;
                    Assert.True(grid.IsEffectivelyVisible);
                    var viewport = grid.GetVisualDescendants().OfType<DataGridRowsPresenter>().Single();
                    var rows = viewport.GetVisualDescendants().OfType<DataGridRow>()
                        .Where(row => row.IsVisible && row.DataContext is KitListItemViewModel)
                        .OrderBy(row => row.TranslatePoint(default, viewport)!.Value.Y).Take(3).ToArray();
                    Assert.Equal(3, rows.Length);
                    foreach (var row in rows)
                    {
                        var top = row.TranslatePoint(default, viewport)!.Value.Y;
                        Assert.True(top >= 0 && top + row.Bounds.Height <= viewport.Bounds.Height + 1,
                            $"{theme}, width {width}, expanded filters {expanded}: row bottom {top + row.Bounds.Height} exceeds viewport {viewport.Bounds.Height} at minimum height {shell.MinHeight}.");
                    }
                    if (theme == ApplicationTheme.Light && expanded && width is 640 or 980)
                    {
                        var content = (Control)shell.Content!;
                        using var bitmap = new RenderTargetBitmap(
                            new PixelSize((int)content.Bounds.Width, (int)content.Bounds.Height), new Vector(96, 96));
                        bitmap.Render(content);
                        bitmap.Save(Path.Combine(AppContext.BaseDirectory, $"kits-minimum-height-{width}.png"), PngBitmapEncoderOptions.Default);
                    }
                }
            }
        }
        finally
        {
            shell.Close();
            themes.ApplyTheme(ApplicationTheme.Light);
        }
    }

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
