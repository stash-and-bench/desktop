using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StashAndBench.Application.ConsumablePhotos;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Controls;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Desktop.Views;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;
using StashAndBench.Domain.ValueObjects;
using StashAndBench.Infrastructure.Persistence;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    // Opt-in documentation capture. Uses real views and services, never the desktop
    // composition root, native pickers, active catalog, or user's preference file.
    private static void CaptureManualScreenshots()
    {
        var destination = Environment.GetEnvironmentVariable("STASH_AND_BENCH_MANUAL_SCREENSHOTS");
        if (string.IsNullOrWhiteSpace(destination)) return;
        Directory.CreateDirectory(destination);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        using var fixture = new Fixture(new ManualImportPicker(), seedInventory: false,
            photoBitmaps: new ConsumablePhotoBitmapService(NullLogger<ConsumablePhotoBitmapService>.Instance));
        var services = fixture.Services;
        var options = services.GetRequiredService<ModelKitDatabaseOptions>();
        var root = Path.GetDirectoryName(options.DatabasePath)!;
        var store = services.GetRequiredService<DesktopSettingsStore>();
        var themes = new ApplicationThemeService(store);
        themes.ApplyTheme(ApplicationTheme.Light);
        SeedManualCatalog(services);
        var navigation = services.GetRequiredService<NavigationViewModel>();
        var shell = new MainWindow { Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
        shell.Show();
        try
        {
            var kits = services.GetRequiredService<KitsListViewModel>();
            kits.InitializeAsync().GetAwaiter().GetResult();
            kits.SelectedKit = kits.Kits.First(kit => kit.Name == "Spitfire Mk.I");
            PumpUntil(() => kits.SelectedKitDetails is not null);
            var kitsPage = new KitsPage();
            Show(kitsPage, kits, NavigationPageKey.Kits);
            Save("kits-overview");
            ExpandFilters(kitsPage);
            Save("kits-filters");
            CollapseFilters(kitsPage);
            Resize(720, 1400);
            SendKey(kitsPage.FindControl<DataGrid>("KitsGrid")!, Avalonia.Input.Key.Enter, Avalonia.Input.KeyModifiers.None);
            PumpUntil(() => kitsPage.FindControl<Control>("DetailsPanel")!.IsVisible);
            Layout();
            CaptureControl(kitsPage.FindControl<Control>("DetailsPanel")!, "kit-details");
            Resize(820, 860);
            shell.FindControl<SplitView>("NavigationSplitView")!.IsPaneOpen = true;
            Save("compact-navigation");

            var kitEditor = services.GetRequiredService<KitEditViewModel>();
            kitEditor.LoadForEditAsync(1).GetAwaiter().GetResult();
            var kitForm = new KitEditForm();
            Show(kitForm, kitEditor);
            Save("kit-editor");
            var unsaved = new MessageDialogWindow("Unsaved changes", "Save your changes before you leave this editor?",
                "Save", "Stay", isDestructive: false, isError: false, showDiscard: true)
                { Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
            try { unsaved.Show(); Layout(); CaptureControl((Control)unsaved.Content!, "unsaved-changes"); }
            finally { unsaved.Close(); }
            var memo = kitForm.GetVisualDescendants().OfType<MarkdownMemoEditor>().Single();
            ((Panel)memo.Content!).Background = (IBrush)memo.FindResource("SurfaceBrush")!;
            memo.BringIntoView();
            Layout();
            CaptureControl(memo, "memo-write");
            memo.FindControl<TabControl>("MemoTabs")!.SelectedIndex = 1;
            Layout();
            CaptureControl(memo, "memo-preview");

            var summary = services.GetRequiredService<SummaryViewModel>();
            summary.InitializeAsync().GetAwaiter().GetResult();
            Show(new SummaryPage(), summary, NavigationPageKey.Summary, height: 1300);
            Save("summary");
            var lookups = services.GetRequiredService<LookupsViewModel>();
            lookups.SelectedLookupType = lookups.LookupTypes.Single(type => type.LookupType == LookupType.Scale);
            lookups.InitializeAsync().GetAwaiter().GetResult();
            lookups.SearchText = "24";
            lookups.SelectedLookupValue = lookups.LookupValues.Single(value => value.Name == "1:24");
            var lookupPage = new LookupsPage();
            Show(lookupPage, lookups, NavigationPageKey.Lookups);
            Assert.Contains(lookupPage.GetVisualDescendants().OfType<Button>(), button =>
                button.IsEffectivelyVisible && button.IsEnabled && Equals(button.Content, "Merge 1/24 into 1:24"));
            Save("lookups");
            var locations = services.GetRequiredService<WorkshopLookupsViewModel>();
            locations.InitializeAsync().GetAwaiter().GetResult();
            Show(new WorkshopLookupsPage(), locations, NavigationPageKey.WorkshopLookups);
            locations.SelectedValue = locations.Values.FirstOrDefault();
            Save("storage-locations");

            var inventory = services.GetRequiredService<InventoryViewModel>();
            inventory.ActivateAsync(InventoryScope.All).GetAwaiter().GetResult();
            inventory.OpenAsync(new InventoryKey(InventoryScope.Tools, 1)).GetAwaiter().GetResult();
            Show(new InventoryPage(), inventory, NavigationPageKey.Inventory);
            Save("inventory");
            Resize(640, 800);
            inventory.IsDetailsOpen = false;
            Layout();
            Save("compact-inventory");

            inventory.ActivateAsync(InventoryScope.Tools).GetAwaiter().GetResult();
            var tools = services.GetRequiredService<ToolsListViewModel>();
            tools.OpenToolDetailsAsync(1).GetAwaiter().GetResult();
            var toolInventory = new InventoryPage();
            Show(toolInventory, inventory, NavigationPageKey.Inventory);
            var toolsPage = toolInventory.GetVisualDescendants().OfType<ToolsPage>().Single();
            ExpandFilters(toolsPage);
            Save("tools");
            // Compact details give the maintenance and relationship controls enough
            // width for readable examples without shrinking the inventory columns.
            CollapseFilters(toolsPage);
            Resize(720, 1100);
            tools.IsDetailsOpen = true;
            Layout();
            Save("tool-details");
            var linksLabel = toolsPage.GetVisualDescendants().OfType<TextBlock>()
                .Single(text => text.Text == "Linked materials");
            ScrollDetailsTo(toolsPage, linksLabel);
            Save("tool-relationships");
            var history = toolsPage.GetVisualDescendants().OfType<Expander>()
                .Single(expander => Equals(expander.Header, "Maintenance history and costs"));
            history.IsExpanded = true;
            Layout();
            history.BringIntoView();
            Layout();
            Save("maintenance-history");

            var toolEditor = services.GetRequiredService<ToolEditViewModel>();
            toolEditor.LoadForEditAsync(1).GetAwaiter().GetResult();
            Show(new ToolEditPage(), toolEditor);
            Save("tool-editor");
            toolEditor.StartNewAsync().GetAwaiter().GetResult();
            Layout();
            Save("add-tool");
            locations.SelectedLookupType = locations.LookupTypes.Single(option => option.LookupType == StashAndBench.Application.Workshop.WorkshopLookupType.ToolCategory);
            Show(new WorkshopLookupsPage(), locations, NavigationPageKey.WorkshopLookups);
            locations.SelectedValue = locations.Values.First();
            Save("tool-categories");
            var due = services.GetRequiredService<MaintenanceDueViewModel>();
            due.InitializeAsync().GetAwaiter().GetResult();
            var duePage = new MaintenanceDuePage();
            Show(duePage, due, NavigationPageKey.MaintenanceDue);
            Resize(1800, 980);
            ExpandFilters(duePage);
            Save("maintenance-due");
            var maintenance = services.GetRequiredService<MaintenanceEditViewModel>();
            maintenance.LoadForEditAsync(1).GetAwaiter().GetResult();
            Show(new MaintenanceEditPage(), maintenance);
            Save("maintenance-editor");

            inventory.ActivateAsync(InventoryScope.Materials).GetAwaiter().GetResult();
            var consumables = services.GetRequiredService<ConsumablesListViewModel>();
            consumables.OpenConsumableDetailsAsync(1).GetAwaiter().GetResult();
            PumpUntil(() => consumables.SelectedConsumableDetails?.IsLoadingPhoto == false);
            var materialInventory = new InventoryPage();
            Show(materialInventory, inventory, NavigationPageKey.Inventory);
            var consumablesPage = materialInventory.GetVisualDescendants().OfType<ConsumablesPage>().Single();
            foreach (var row in consumables.Consumables)
                consumables.LoadThumbnailAsync(row).GetAwaiter().GetResult();
            ExpandFilters(consumablesPage);
            Save("consumables");
            CollapseFilters(consumablesPage);
            Resize(720, 1100);
            consumables.IsDetailsOpen = true;
            Layout();
            Save("consumable-details");
            consumables.IsDetailsOpen = false;
            Save("compact-consumables");
            consumables.IsDetailsOpen = true;
            // Move to Stock for a focused screenshot of immediate quantity actions.
            var stock = consumablesPage.GetVisualDescendants().OfType<TextBlock>()
                .First(text => text.Text == "Stock");
            ScrollDetailsTo(consumablesPage, stock);
            Layout();
            Save("stock-actions");

            var consumableEditor = services.GetRequiredService<ConsumableEditViewModel>();
            consumableEditor.LoadForEditAsync(1).GetAwaiter().GetResult();
            var consumableForm = new ConsumableEditPage();
            Show(consumableForm, consumableEditor);
            Save("consumable-editor");
            var photoSection = consumableForm.GetVisualDescendants().OfType<Expander>()
                .Single(section => Equals(section.Header, "Photo"));
            photoSection.IsExpanded = true;
            Layout();
            photoSection.BringIntoView();
            Layout();
            CaptureControl(photoSection, "consumable-photo");
            using (var image = new Bitmap(new MemoryStream(_manualPhoto!)))
            {
                var preview = new ConsumablePhotoPreviewWindow("Sample sanding sheets", image)
                    { Width = 920, Height = 740, Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
                try { preview.Show(); Layout(); CaptureControl((Control)preview.Content!, "photo-preview"); }
                finally { preview.Close(); }
            }
            consumableEditor.StartNewAsync().GetAwaiter().GetResult();
            Show(new ConsumableEditPage(), consumableEditor);
            Save("add-material");
            inventory.ActivateAsync(InventoryScope.Tools).GetAwaiter().GetResult();
            tools.OpenToolDetailsAsync(1).GetAwaiter().GetResult();
            Show(new InventoryPage(), inventory, NavigationPageKey.Inventory);
            tools.AddConsumableRelationshipCommand.Execute(null);
            PumpUntil(() => inventory.IsLinking);
            Layout();
            Save("relationship-editor");
            Resize(640, 800);
            Save("compact-link");
            inventory.LinkEditor!.CancelCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            PumpUntil(() => !inventory.IsLinking);

            var import = services.GetRequiredService<ImportViewModel>();
            var validation = import.SelectFileCommand.ExecuteAsync(null);
            PumpUntil(() => validation.IsCompleted);
            validation.GetAwaiter().GetResult();
            var importPage = new ImportPage();
            Show(importPage, import, NavigationPageKey.Import, height: 1100);
            Save("import-validation");
            var importScroll = importPage.GetVisualDescendants().OfType<ScrollViewer>().First();
            importScroll.ScrollToEnd();
            Save("import-results");
            Show(new ExportPage(), services.GetRequiredService<ExportViewModel>(), NavigationPageKey.Export);
            Save("export");
            var backup = services.GetRequiredService<BackupViewModel>();
            backup.InitializeAsync().GetAwaiter().GetResult();
            backup.BackUpToOneDriveCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            backup.SelectedBackup = backup.AvailableBackups.First();
            Show(new BackupPage(), backup, NavigationPageKey.Backup, height: 1100);
            Save("backup");
            // Exercise the real confirmation text but leave Confirm false: no restore.
            backup.RestoreSelectedBackupCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            var confirmation = new MessageDialogWindow("Restore selected backup", SamplePath(fixture.Dialogs.LastConfirmation!),
                "Restore selected backup", "Cancel", isDestructive: true, isError: false)
                { Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
            try { confirmation.Show(); Layout(); CaptureControl((Control)confirmation.Content!, "restore-confirmation"); }
            finally { confirmation.Close(); }

            var currency = new LocalCurrencySettingsService(new CurrencyOptions(), store);
            var settings = new SettingsViewModel(themes, currency, store);
            Show(new SettingsPage(), settings, NavigationPageKey.Settings);
            Save("settings");
            themes.ApplyTheme(ApplicationTheme.BootstrapDark);
            Save("settings-dark");
            themes.ApplyTheme(ApplicationTheme.Light);
            using (var diagnostics = new LocalDiagnostics(new TestTimeProvider(), Path.Combine(root, "Logs")))
            {
                var paths = new DesktopStartupPaths(Path.Combine(root, "appsettings.json"),
                    Path.Combine(root, "desktop-settings.json"), options.DatabasePath);
                var recovery = new StartupFailureWindow(new StartupFailure(StartupStage.Configuration, paths, diagnostics))
                    { Width = 780, Height = 720, Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
                try
                {
                    recovery.Show();
                    recovery.Measure(new Size(780, 720));
                    recovery.Arrange(new Rect(0, 0, 780, 720));
                    ((Grid)recovery.Content!).Background = recovery.Background;
                    Layout();
                    CaptureControl((Control)recovery.Content!, "startup-recovery");
                }
                finally { recovery.Close(); }
            }
            Assert.Empty(fixture.Dialogs.Errors);
        }
        finally { shell.Close(); _manualPhoto = null; }

        void Show(UserControl page, PageViewModelBase model, NavigationPageKey? key = null, int height = 980)
        {
            if (key.HasValue)
            {
                // Keep the sidebar selection aligned with main-page examples.
                navigation.SelectedPrimaryItem = navigation.PrimaryItems.FirstOrDefault(item => item.PageKey == key);
                navigation.SelectedWorkshopItem = navigation.WorkshopItems.FirstOrDefault(item => item.PageKey == key);
                navigation.SelectedToolItem = navigation.ToolItems.FirstOrDefault(item => item.PageKey == key);
                navigation.SelectedSettingsItem = navigation.SettingsItems.FirstOrDefault(item => item.PageKey == key);
            }
            shell.DataContext = new { ApplicationTitle = "Stash & Bench", Navigation = navigation,
                CurrentPage = model, IsNormalWorkEnabled = true, ShowDatabaseOperation = false,
                DatabasePath = "Isolated sample catalog" };
            page.DataContext = model;
            shell.FindControl<Border>("PageContentBorder")!.Child = page;
            Resize(1440, height);
        }
        void Resize(int width, int height)
        {
            shell.Width = width; shell.Height = height;
            Layout();
            ((Control)shell.Content!).Measure(new Size(width, height));
            ((Control)shell.Content!).Arrange(new Rect(0, 0, width, height));
            var split = shell.FindControl<SplitView>("NavigationSplitView")!;
            split.DisplayMode = width < 980 ? SplitViewDisplayMode.CompactOverlay : SplitViewDisplayMode.CompactInline;
            split.IsPaneOpen = width >= 980;
            Layout();
        }
        void Save(string name) => CaptureControl((Control)shell.Content!, name);
        // Substitute only rendered labels. The services always use the isolated fixture.
        string SamplePath(string text) => text
            .Replace(options.DatabasePath, @"C:\Sample\StashAndBench\stash-and-bench.db", StringComparison.OrdinalIgnoreCase)
            .Replace(root, @"C:\Sample\StashAndBench", StringComparison.OrdinalIgnoreCase);

        void CaptureControl(Control control, string name)
        {
            if (name is "backup" or "startup-recovery")
            {
                foreach (var label in control.GetVisualDescendants().OfType<TextBlock>().ToArray())
                {
                    if (label.Text is { } text && text.Contains(root, StringComparison.OrdinalIgnoreCase))
                        label.Text = SamplePath(text);
                }
            }
            // Finish SplitView/selection transitions before taking a client-area image.
            var settling = System.Diagnostics.Stopwatch.StartNew();
            while (settling.ElapsedMilliseconds < 300)
            {
                Layout();
                Thread.Sleep(10);
            }
            Layout();
            Assert.True(control.Bounds.Width > 0 && control.Bounds.Height > 0, name);
            foreach (var label in control.GetVisualDescendants().OfType<TextBlock>())
            {
                var text = label.Text ?? string.Empty;
                Assert.False(text.Contains(root, StringComparison.OrdinalIgnoreCase)
                    || text.Contains(@"\Users\", StringComparison.OrdinalIgnoreCase),
                    $"Private path in manual capture {name}.");
            }
            using var bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(control.Bounds.Width),
                (int)Math.Ceiling(control.Bounds.Height)), new Vector(96, 96));
            bitmap.Render(control);
            bitmap.Save(Path.Combine(destination, name + ".png"), PngBitmapEncoderOptions.Default);
        }
        static void Layout() => Dispatcher.UIThread.RunJobs();
        static void ExpandFilters(Control page)
        {
            foreach (var panel in page.GetVisualDescendants().OfType<FilterPanel>()) panel.IsExpanded = true;
            Layout();
        }
        static void CollapseFilters(Control page)
        {
            foreach (var panel in page.GetVisualDescendants().OfType<FilterPanel>()) panel.IsExpanded = false;
            Layout();
        }
        static void ScrollDetailsTo(Control page, Control target)
        {
            var scroll = page.FindControl<Control>("DetailsPanel")!
                .GetVisualDescendants().OfType<ScrollViewer>().First();
            scroll.Offset = new Vector(0, target.TranslatePoint(default, (Visual)scroll.Content!)!.Value.Y);
            Layout();
        }
    }

    private static byte[]? _manualPhoto;

    private static void SeedManualCatalog(IServiceProvider services)
    {
        using var db = services.GetRequiredService<IDbContextFactory<StashAndBenchDbContext>>().CreateDbContext();
        var manufacturer = db.Manufacturers.First(item => item.Name == "Tamiya");
        var scale = db.Scales.First(scale => scale.Name == "1/72");
        var kind = db.KitKinds.First(item => item.Name == "Plane");
        var seller = new Seller { Name = "Local hobby shop" };
        var location = new StorageLocation { Name = "Workbench drawer", Description = "Daily-use equipment and supplies", IsActive = true };
        db.AddRange(seller, location, new Scale { Name = "1:24" });
        db.SaveChanges();
        var names = new[] { "Spitfire Mk.I", "Panzer IV Ausf.H", "P-51D Mustang", "Rally car", "Tiger I", "Hawker Hurricane" };
        for (var i = 0; i < names.Length; i++)
            db.ModelKits.Add(new ModelKit { Name = names[i], ManufacturerId = manufacturer.Id,
                ScaleId = i is 1 or 4 ? db.Scales.First(item => item.Name == "1/35").Id
                    : i == 3 ? db.Scales.First(item => item.Name == "1/24").Id : scale.Id,
                KitKindId = i is 1 or 4 ? db.KitKinds.First(item => item.Name == "AFV").Id
                    : i == 3 ? db.KitKinds.First(item => item.Name == "Car").Id : kind.Id,
                ManufacturerCode = $"KIT-{100 + i}",
                Status = i == 2 ? KitStatus.Completed : i == 3 ? KitStatus.Started : KitStatus.Owned,
                SellerId = seller.Id, BoughtDate = new DateOnly(2026, 9, 12), OriginalCostAmount = 24.95m,
                OriginalCostCurrency = CurrencyCode.Usd, CostUsd = 24.95m, CostEur = 22.95m,
                CostLocal = 1022.95m, LocalCurrencyCode = "UAH", ExternalUrl = "https://example.com/model-kit",
                Notes = "## Build plan\n**Cockpit first**, then dry-fit the wings.\n- Check the canopy fit\n- Use *thin coats* of primer\n\nMask with `6 mm tape`." });
        for (var i = 0; i < 3; i++)
        {
            db.Tools.Add(new Tool { Name = new[] { "Precision airbrush", "Bench compressor", "Pin vise" }[i],
                ToolCategoryId = db.ToolCategories.First(item => item.Name == new[] { "Airbrushes", "Compressors", "Drilling" }[i]).Id,
                ManufacturerId = manufacturer.Id, Quantity = 1,
                Status = ToolStatus.Available, Condition = ToolCondition.Good, StorageLocationId = location.Id,
                IsFavorite = i == 0, IsMaintenanceTrackingEnabled = true, OriginalCostAmount = 95,
                OriginalCostCurrency = CurrencyCode.Usd, CostUsd = 95, CostEur = 87.4m,
                CostLocal = 3895, LocalCurrencyCode = "UAH", PurchaseDate = new DateOnly(2026, 2, 14),
                WarrantyExpirationDate = new DateOnly(2027, 2, 14), Description = "Reusable workshop equipment" });
        }
        var supplyNames = new[] { "Sanding sheets", "Airbrush cleaner", "Spare needle", "Masking tape", "Plastic cement" };
        for (var i = 0; i < supplyNames.Length; i++)
            db.Consumables.Add(new Consumable { Name = supplyNames[i],
                ConsumableCategoryId = db.ConsumableCategories.First(item => item.Name == new[] {
                    "Sandpaper and Sanding Media", "Airbrush Cleaning", "Replacement Parts", "Masking Materials", "Adhesives" }[i]).Id,
                ManufacturerId = manufacturer.Id, TrackingMode = i == 1 ? ConsumableTrackingMode.ApproximateLevel : ConsumableTrackingMode.ExactQuantity,
                CurrentQuantity = i == 2 ? 0 : i == 0 ? 2 : 6, MinimumQuantity = 3, TargetQuantity = 10,
                QuantityUnit = i == 0 ? ConsumableQuantityUnit.Sheets : i == 2 ? ConsumableQuantityUnit.Pieces
                    : i == 3 ? ConsumableQuantityUnit.Rolls : ConsumableQuantityUnit.Bottles,
                ApproximateLevel = ConsumableApproximateLevel.Low,
                StorageLocationId = location.Id, ProductCode = $"SUP-{i + 1:00}",
                PurchaseDate = new DateOnly(2026, 9, 12), ExpirationDate = i == 4 ? new DateOnly(2026, 11, 10) : null,
                Notes = "Keep dry. Use **fine grit** for the final finish." });
        db.SaveChanges();
        for (var i = 0; i < 3; i++)
            db.ToolMaintenanceRecords.Add(new ToolMaintenanceRecord { ToolId = i + 1,
                MaintenanceDate = new DateOnly(2026, 10, 1), MaintenanceType = MaintenanceType.Cleaning,
                Description = "Cleaned and checked moving parts", NextMaintenanceDate = new DateOnly(2026, 10, 20 + i * 4),
                OriginalCostAmount = 5, OriginalCostCurrency = CurrencyCode.Usd, PerformedBy = "Owner" });
        db.ToolMaintenanceRecords.Add(new ToolMaintenanceRecord { ToolId = 1,
            MaintenanceDate = new DateOnly(2026, 9, 1), MaintenanceType = MaintenanceType.Inspection,
            Description = "Inspected seals and nozzle", NextMaintenanceDate = new DateOnly(2026, 10, 1) });
        db.ToolConsumables.Add(new ToolConsumable { ToolId = 1, ConsumableId = 1,
            RelationshipType = ToolConsumableRelationshipType.Recommended, Notes = "For surface preparation" });
        db.ToolConsumables.Add(new ToolConsumable { ToolId = 1, ConsumableId = 2,
            RelationshipType = ToolConsumableRelationshipType.Required, Notes = "Clean after use" });
        db.ToolConsumables.Add(new ToolConsumable { ToolId = 1, ConsumableId = 3,
            RelationshipType = ToolConsumableRelationshipType.ReplacementPart });
        db.SaveChanges();
        // A deliberately simple sample image; no external product photo or user file.
        var sample = new Border { Width = 480, Height = 280, Background = new SolidColorBrush(Color.Parse("#e6dece")),
            Padding = new Thickness(32), Child = new TextBlock { Text = "SANDING SHEETS\n\n800  /  1200  /  2000\n\nSample inventory image",
                Foreground = Brushes.Black, FontSize = 25, FontWeight = FontWeight.SemiBold } };
        var window = new Window { Content = sample, Width = 480, Height = 280, Opacity = 0,
            ShowInTaskbar = false, ShowActivated = false };
        try
        {
            window.Show();
            sample.Measure(new Size(480, 280)); sample.Arrange(new Rect(0, 0, 480, 280));
            Dispatcher.UIThread.RunJobs();
            using var image = new RenderTargetBitmap(new PixelSize(480, 280), new Vector(96, 96));
            image.Render(sample);
            using var stream = new MemoryStream();
            image.Save(stream, PngBitmapEncoderOptions.Default);
            _manualPhoto = stream.ToArray();
            using var thumbnail = new RenderTargetBitmap(new PixelSize(240, 140), new Vector(48, 48));
            thumbnail.Render(sample);
            using var thumbnailStream = new MemoryStream();
            thumbnail.Save(thumbnailStream, PngBitmapEncoderOptions.Default);
            services.GetRequiredService<IConsumablePhotoService>().SetAsync(1, new ProcessedConsumablePhoto {
                Content = _manualPhoto, ThumbnailContent = thumbnailStream.ToArray(), ContentType = "image/png",
                Width = 480, Height = 280, ThumbnailWidth = 240, ThumbnailHeight = 140
            }).GetAwaiter().GetResult();
        }
        finally { window.Close(); }
    }

    private sealed class ManualImportPicker : IImportFileOpenService
    {
        public ManualImportPicker() { }

        public Task<ImportFileSelection?> SelectScalematesCsvAsync(CancellationToken cancellationToken) =>
            Task.FromResult<ImportFileSelection?>(new("sample-stash.csv", "Sample Scalemates export",
                System.Text.Encoding.UTF8.GetBytes(ScalematesImportTests.Csv(
                    ScalematesImportTests.Row("Bf 109E", "https://example.com/bf109"),
                    ScalematesImportTests.Row("", "https://example.com/invalid")))));
    }
}
