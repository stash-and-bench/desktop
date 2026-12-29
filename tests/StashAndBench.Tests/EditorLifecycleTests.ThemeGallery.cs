using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application.Currencies;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Controls;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Desktop.Views;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Domain.ValueObjects;
using StashAndBench.Infrastructure.Persistence;
using SkiaSharp;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    private static void VerifyCollectionThemeGallery()
    {
        using var fixture = new Fixture();
        var services = fixture.Services;
        SeedThemeCatalog(services);
        var store = services.GetRequiredService<DesktopSettingsStore>();
        var themes = new ApplicationThemeService(store);
        var settings = new SettingsViewModel(themes, new LocalCurrencySettingsService(new CurrencyOptions(), store), store);
        var navigation = services.GetRequiredService<NavigationViewModel>();
        var kits = services.GetRequiredService<KitsListViewModel>();
        kits.InitializeAsync().GetAwaiter().GetResult();
        kits.SelectedKit = kits.Kits.Single(kit => kit.Id == 1);
        PumpUntil(() => kits.SelectedKitDetails is not null);
        var inventory = services.GetRequiredService<InventoryViewModel>();
        var consumables = services.GetRequiredService<ConsumablesListViewModel>();
        consumables.OpenConsumableDetailsAsync(1).GetAwaiter().GetResult();
        var tools = services.GetRequiredService<ToolsListViewModel>();
        tools.OpenToolDetailsAsync(1).GetAwaiter().GetResult();
        var summary = services.GetRequiredService<SummaryViewModel>();
        summary.InitializeAsync().GetAwaiter().GetResult();
        var editor = services.GetRequiredService<KitEditViewModel>();
        editor.LoadForEditAsync(1).GetAwaiter().GetResult();
        var shell = new MainWindow { Width = 1440, Height = 960, Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
        var output = Path.Combine(AppContext.BaseDirectory, "theme-gallery");
        Directory.CreateDirectory(output);
        try
        {
            shell.Show();
            foreach (var option in themes.AvailableThemes.Where(option => (int)option.Theme >= 5))
            {
                settings.SelectedTheme = settings.Themes.Single(item => item.Theme == option.Theme);
                Show(new KitsPage(), kits, NavigationPageKey.Kits, "kits");
                inventory.ActivateAsync(InventoryScope.Materials).GetAwaiter().GetResult();
                Show(new InventoryPage(), inventory, NavigationPageKey.Inventory, "consumables");
                inventory.ActivateAsync(InventoryScope.Tools).GetAwaiter().GetResult();
                Show(new InventoryPage(), inventory, NavigationPageKey.Inventory, "tools");
                Show(new SummaryPage(), summary, NavigationPageKey.Summary, "summary");
                Show(new KitEditForm(), editor, NavigationPageKey.AddKit, "editor");
                Show(new SettingsPage(), settings, NavigationPageKey.Settings, "settings");
                var sheet = CreateThemeStateSheet();
                Show(sheet, settings, NavigationPageKey.Settings, "states");
                var combo = sheet.GetVisualDescendants().OfType<WheelComboBox>().Single();
                combo.IsDropDownOpen = true;
                Layout();
                var popup = combo.GetVisualDescendants().OfType<Popup>().Single();
                Assert.True(popup.IsOpen);
                Capture((Control)popup.Child!, "dropdown");
                combo.IsDropDownOpen = false;
                var menu = new ThemeGalleryMenuFlyout();
                menu.Items.Add(new MenuItem { Header = "Edit selected record" });
                menu.Items.Add(new MenuItem { Header = "Export selection" });
                menu.Items.Add(new Separator());
                menu.Items.Add(new MenuItem { Header = "Unavailable action", IsEnabled = false });
                var anchor = sheet.GetVisualDescendants().OfType<Button>().First();
                menu.ShowAt(anchor);
                Layout();
                // Popups have their own native root; render the presenter directly.
                Capture(Assert.IsAssignableFrom<Control>(menu.CapturedPresenter), "menu");
                Assert.True(menu.IsOpen);
                menu.Hide();
                var dialog = new MessageDialogWindow("Remove this record?", "Related links will be removed. The other inventory records are kept.", "Remove", "Cancel", true, false)
                    { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
                try { dialog.Show(shell); Layout(); Capture((Control)dialog.Content!, "dialog"); }
                finally { dialog.Close(); }
                using var image = new SKBitmap(400, 240);
                image.Erase(new SKColor(190, 172, 139));
                using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
                using var stream = new MemoryStream(encoded.ToArray());
                using var bitmap = new Bitmap(stream);
                var photo = new ConsumablePhotoPreviewWindow("Synthetic sample photograph", bitmap)
                    { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
                try { photo.Show(shell); Layout(); Capture((Control)photo.Content!, "photo"); }
                finally { photo.Close(); }
                continue;

                void Show(UserControl page, PageViewModelBase model, NavigationPageKey key, string name)
                {
                    navigation.SelectedPrimaryItem = navigation.PrimaryItems.FirstOrDefault(item => item.PageKey == key);
                    navigation.SelectedWorkshopItem = navigation.WorkshopItems.FirstOrDefault(item => item.PageKey == key);
                    navigation.SelectedToolItem = navigation.ToolItems.FirstOrDefault(item => item.PageKey == key);
                    navigation.SelectedSettingsItem = navigation.SettingsItems.FirstOrDefault(item => item.PageKey == key);
                    if (ReferenceEquals(model, editor)) editor.LoadForEditAsync(1).GetAwaiter().GetResult();
                    shell.DataContext = new { ApplicationTitle = "Stash & Bench", Navigation = navigation,
                        CurrentPage = model, IsNormalWorkEnabled = true, ShowDatabaseOperation = false, DatabasePath = "Isolated synthetic collection" };
                    page.DataContext = model;
                    shell.FindControl<Border>("PageContentBorder")!.Child = page;
                    Layout();
                    if (name == "states")
                    {
                        foreach (var button in page.GetVisualDescendants().OfType<Button>().Where(button => button.Tag is string))
                        {
                            var state = (string)button.Tag!;
                            if (state is "Hover" or "Pressed") ((IPseudoClasses)button.Classes).Add(":pointerover");
                            if (state == "Pressed") ((IPseudoClasses)button.Classes).Add(":pressed");
                            if (state == "Focus") ((IPseudoClasses)button.Classes).Add(":focus-visible");
                        }
                    }
                    // Finish the built-in SplitView transition before rasterizing.
                    var settling = System.Diagnostics.Stopwatch.StartNew();
                    while (settling.ElapsedMilliseconds < 160) { Layout(); Thread.Sleep(10); }
                    if (name == "states")
                    {
                        foreach (var button in page.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("primary") && button.IsEnabled))
                        {
                            var role = (button.Tag as string) switch { "Hover" => "AccentHoverBrush", "Pressed" => "AccentPressedBrush", _ => "AccentBrush" };
                            var presenter = button.GetVisualDescendants().OfType<ContentPresenter>().Single(item => item.Name == "PART_ContentPresenter");
                            Assert.Equal(((SolidColorBrush)button.FindResource(role)!).Color, Assert.IsType<SolidColorBrush>(presenter.Background).Color);
                        }
                    }
                    Capture((Control)shell.Content!, name);
                }

                void Capture(Control control, string name)
                {
                    Layout();
                    Assert.True(control.Bounds.Width > 0 && control.Bounds.Height > 0);
                    using var render = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(control.Bounds.Width), (int)Math.Ceiling(control.Bounds.Height)), new Vector(96, 96));
                    render.Render(control);
                    var path = Path.Combine(output, $"{option.Theme}-{name}.png");
                    render.Save(path, PngBitmapEncoderOptions.Default);
                    if (name == "kits")
                    {
                        // Measure actual composited pixels, including the native
                        // DataGrid selection overlay, rather than only its tokens.
                        using var pixels = SKBitmap.Decode(path);
                        var row = shell.GetVisualDescendants().OfType<DataGridRow>().Single(row => row.IsSelected);
                        var point = row.TranslatePoint(new Point(6, 6), control)!.Value;
                        var selected = Pixel((int)point.X, (int)point.Y);
                        var text = ((SolidColorBrush)row.FindResource("SelectionTextBrush")!).Color;
                        var nav = Pixel(2, Math.Min(850, pixels.Height - 40));
                        var main = Pixel(pixels.Width - 12, 45);
                        var navText = ((SolidColorBrush)shell.FindResource("NavigationMutedBrush")!).Color;
                        var mainText = ((SolidColorBrush)shell.FindResource("MutedTextBrush")!).Color;
                        var report = new[] { "Role\tRendered background\tContrast",
                            $"Selected row\t{selected}\t{Ratio(text, selected):F2}",
                            $"Navigation caption\t{nav}\t{Ratio(navText, nav):F2}",
                            $"Main caption\t{main}\t{Ratio(mainText, main):F2}" };
                        File.WriteAllLines(Path.Combine(output, $"{option.Theme}-rendered-contrast.tsv"), report);
                        Assert.True(Ratio(text, selected) >= 4.5, $"{option.Theme}: rendered selection contrast.");
                        Assert.True(Ratio(navText, nav) >= 4.5, $"{option.Theme}: rendered navigation contrast.");
                        Assert.True(Ratio(mainText, main) >= 4.5, $"{option.Theme}: rendered main-pane contrast.");

                        Color Pixel(int x, int y)
                        {
                            var color = pixels.GetPixel(x, y);
                            return Color.FromRgb(color.Red, color.Green, color.Blue);
                        }
                    }
                }
            }
            RenderThemeContactSheets(output, themes.AvailableThemes.Where(option => (int)option.Theme >= 5).ToArray());
        }
        finally { shell.Close(); themes.ApplyTheme(ApplicationTheme.Light); }

        static void Layout() { Dispatcher.UIThread.RunJobs(); }
    }

    private static void RenderThemeContactSheets(string output, ApplicationThemeOption[] options)
    {
        foreach (var page in new[] { "kits", "settings", "consumables", "editor", "states", "summary", "tools" })
        {
            using var sheet = new SKBitmap(1440, 2080);
            using var canvas = new SKCanvas(sheet);
            canvas.Clear(new SKColor(235, 235, 235));
            using var font = new SKFont(SKTypeface.Default, 22);
            using var ink = new SKPaint { Color = new SKColor(30, 30, 30), IsAntialias = true };
            for (var index = 0; index < options.Length; index++)
            {
                var x = index % 2 * 720;
                var y = index / 2 * 520;
                canvas.DrawText(options[index].Name, x + 12, y + 28, SKTextAlign.Left, font, ink);
                using var frame = SKBitmap.Decode(Path.Combine(output, $"{options[index].Theme}-{page}.png"));
                canvas.DrawBitmap(frame, new SKRect(x, y + 40, x + 720, y + 520), new SKSamplingOptions(SKFilterMode.Linear));
            }
            using var png = sheet.Encode(SKEncodedImageFormat.Png, 100);
            using var file = File.Create(Path.Combine(output, $"comparison-{page}.png"));
            png.SaveTo(file);
        }
    }

    private static UserControl CreateThemeStateSheet()
    {
        var panel = new StackPanel { Spacing = 14 };
        panel.Children.Add(new TextBlock { Text = "Interaction states · normal / hover / pressed / focus / disabled", Classes = { "section-title" } });
        foreach (var kind in new[] { "primary", "secondary", "success", "danger", "" })
        {
            var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 12 };
            foreach (var state in new[] { "Normal", "Hover", "Pressed", "Focus", "Disabled" })
            {
                var button = new Button { Content = (kind == "" ? "Default" : kind) + " · " + state, IsEnabled = state != "Disabled", Tag = state };
                if (kind != "") button.Classes.Add(kind);
                if (state is "Hover" or "Pressed" or "Focus")
                    ((IPseudoClasses)button.Classes).Add(state switch { "Hover" => ":pointerover", "Pressed" => ":pressed", _ => ":focus-visible" });
                row.Children.Add(button);
            }
            panel.Children.Add(row);
        }
        var input = new TextBox { Text = "A focused field with validation feedback", Classes = { "form-input" } };
        DataValidationErrors.SetErrors(input, new[] { "A value is required. Correct the highlighted field." });
        ((IPseudoClasses)input.Classes).Add(":focus");
        panel.Children.Add(input);
        panel.Children.Add(new TextBox { Text = "Unavailable input", IsEnabled = false });
        panel.Children.Add(new WheelComboBox { ItemsSource = new[] { "Porcelain surface", "Selected option", "Another option", "Final option" }, SelectedIndex = 1, Classes = { "form-input" } });
        panel.Children.Add(new CheckBox { Content = "Selected and available", IsChecked = true });
        panel.Children.Add(new CheckBox { Content = "Unchecked option", IsChecked = false });
        foreach (var (kind, text) in new[] { ("success", "Saved successfully"), ("warning", "Maintenance is due soon"), ("danger", "An operation failed"), ("info", "Changes apply immediately") })
            panel.Children.Add(new Border { Classes = { "alert", kind }, Child = new TextBlock { Text = text } });
        panel.Children.Add(new MarkdownMemoViewer { Markdown = "**Memo preview** with *emphasis*, `inline code`, and [a safe link](https://example.com)." });
        return new UserControl { Content = new ScrollViewer { Content = panel } };
    }

    private sealed class ThemeGalleryMenuFlyout : MenuFlyout
    {
        public ThemeGalleryMenuFlyout() { }
        public Control? CapturedPresenter { get; private set; }
        protected override Control CreatePresenter() => CapturedPresenter = base.CreatePresenter();
    }

    private static void SeedThemeCatalog(IServiceProvider services)
    {
        using var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        var kit = db.ModelKits.Single();
        kit.Name = "Coastal patrol aircraft";
        kit.Notes = "## Build plan\n**Dry-fit first**, then prepare the cockpit.\n- Check wing alignment\n- Apply *thin coats*\n\nMask the canopy with `6 mm tape`.";
        var tool = db.Tools.Single();
        tool.Name = "Precision airbrush";
        tool.IsMaintenanceTrackingEnabled = true;
        db.ToolMaintenanceRecords.Single().NextMaintenanceDate = new DateOnly(2026, 10, 20);
        var consumable = db.Consumables.Single();
        consumable.Name = "Airbrush cleaner";
        consumable.TrackingMode = ConsumableTrackingMode.ExactQuantity;
        consumable.CurrentQuantity = 2;
        consumable.MinimumQuantity = 3;
        consumable.QuantityUnit = ConsumableQuantityUnit.Bottles;
        consumable.Notes = "Keep the cap **tightly closed**. Clean with `lint-free cloth`.";
        var names = new[] { "Night reconnaissance aircraft", "Desert patrol vehicle", "Ocean research vessel", "Classic rally coupe", "Heavy cargo aircraft", "Mountain rescue helicopter" };
        var supplies = new[] { "Masking tape", "Fine sanding sheets", "Surface primer", "Plastic cement", "Detail brush", "Spare nozzle" };
        for (var i = 0; i < 24; i++)
        {
            db.ModelKits.Add(new ModelKit { Name = names[i % names.Length] + $" · {i + 1:00}", ManufacturerId = kit.ManufacturerId,
                ScaleId = kit.ScaleId, KitKindId = kit.KitKindId, ManufacturerCode = $"MK-{200 + i}", Status = (KitStatus)(i % 5),
                BoughtDate = new DateOnly(2026, 9, 12), OriginalCostAmount = 24.95m + i, OriginalCostCurrency = CurrencyCode.Usd,
                CostUsd = 24.95m + i, CostEur = 23 + i, CostLocal = 1023 + i, LocalCurrencyCode = "UAH" });
            db.Consumables.Add(new Consumable { Name = supplies[i % supplies.Length] + $" · {i + 1:00}", ConsumableCategoryId = consumable.ConsumableCategoryId,
                TrackingMode = ConsumableTrackingMode.ExactQuantity, CurrentQuantity = i % 7, MinimumQuantity = 3,
                QuantityUnit = ConsumableQuantityUnit.Pieces, ProductCode = $"SUP-{200 + i}", ExpirationDate = new DateOnly(2026, 10, 15).AddDays(i) });
            db.Tools.Add(new Tool { Name = new[] { "Pin vise", "Bench compressor", "Cutting mat", "Sprue cutter" }[i % 4] + $" · {i + 1:00}",
                ToolCategoryId = tool.ToolCategoryId, Quantity = 1, Status = ToolStatus.Available, Condition = ToolCondition.Good });
        }
        db.SaveChanges();
    }
}
