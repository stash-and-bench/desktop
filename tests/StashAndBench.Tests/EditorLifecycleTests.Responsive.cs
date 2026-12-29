using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using StashAndBench.Application.Lookups;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Controls;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.ViewModels;
using StashAndBench.Desktop.Views;

namespace StashAndBench.Tests;

public sealed partial class EditorLifecycleTests
{
    private static void VerifyWorkshopLookupSelection()
    {
        using var fixture = new Fixture(seedInventory: false);
        var manager = fixture.Services.GetRequiredService<WorkshopLookupsViewModel>();
        manager.InitializeAsync().GetAwaiter().GetResult();
        manager.NewName = "Selected location";
        manager.AddCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        var selected = manager.SelectedValue;
        Assert.NotNull(selected);
        manager.Name = "Uncommitted location name";
        var page = new WorkshopLookupsPage { DataContext = manager };
        Assert.Same(selected, manager.SelectedValue);
        var window = new Window { Content = page, Width = 556, Height = 660,
            Opacity = 0, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Same(selected, manager.SelectedValue);
            Assert.Equal("Uncommitted location name", manager.Name);
            var tabs = page.GetVisualDescendants().OfType<TabControl>().Single(control => control.Classes.Contains("manager-tabs"));
            tabs.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Same(selected, manager.SelectedValue);
            Assert.Equal("Uncommitted location name", manager.Name);
            window.Width = 1180;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Same(selected, manager.SelectedValue);
            Assert.Equal("Uncommitted location name", manager.Name);
            manager.SearchText = "Selected";
            Dispatcher.UIThread.RunJobs();
            Assert.Same(selected, page.FindControl<DataGrid>("ValuesGrid")!.SelectedItem);
            Assert.Equal("Uncommitted location name", manager.Name);
            manager.NewName = "Second location";
            manager.AddCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            var grid = page.FindControl<DataGrid>("ValuesGrid")!;
            grid.SetCurrentValue(DataGrid.SelectedItemProperty, selected);
            Assert.Same(selected, manager.SelectedValue);
            manager.NewValueCommand.Execute(null);
            Assert.Null(manager.SelectedValue);
            Assert.Null(grid.SelectedItem);
            Assert.Equal(string.Empty, manager.Name);
        }
        finally { window.Close(); }
    }

    private static void VerifyStartupRecoverySurface()
    {
        var root = Path.Combine(Path.GetTempPath(), "StashAndBench.Recovery.Layout", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using var diagnostics = new LocalDiagnostics(new TestTimeProvider(), Path.Combine(root, "Logs"));
            var paths = new DesktopStartupPaths(Path.Combine(root, "appsettings.json"),
                Path.Combine(root, "settings.json"), Path.Combine(root, "catalog.db"));
            foreach (var stage in Enum.GetValues<StartupStage>())
            {
                var failure = new StartupFailure(stage, paths, diagnostics);
                var window = new StartupFailureWindow(failure)
                {
                    Width = 480, Height = 400, Opacity = 0, ShowActivated = false, ShowInTaskbar = false
                };
                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    window.Measure(new Size(480, 400));
                    window.Arrange(new Rect(0, 0, 480, 400));
                    Assert.Equal(diagnostics.LogDirectory, window.FindControl<SelectableTextBlock>("LogPath")!.Text);
                    var close = window.FindControl<Button>("CloseButton")!;
                    Assert.True(close.IsEffectivelyVisible);
                    Assert.True(window.FindControl<Button>("OpenLogsButton")!.IsEnabled);
                    Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == failure.Title);
                    var content = (Grid)window.Content!;
                    content.Background = window.Background;
                    using var bitmap = new RenderTargetBitmap(
                        new PixelSize((int)content.Bounds.Width, (int)content.Bounds.Height), new Vector(96, 96));
                    bitmap.Render(content);
                    bitmap.Save(Path.Combine(AppContext.BaseDirectory, $"startup-recovery-{stage}.png"), PngBitmapEncoderOptions.Default);
                    close.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    Assert.False(window.IsVisible);
                }
                finally { window.Close(); }
            }
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static void VerifyResponsiveDesign(Fixture fixture)
    {
        var themes = new ApplicationThemeService(fixture.Services.GetRequiredService<DesktopSettingsStore>());
        var shell = new MainWindow
        {
            Opacity = 0, ShowActivated = false, ShowInTaskbar = false,
            DataContext = new
            {
                ApplicationTitle = "Isolated responsive verification", IsNormalWorkEnabled = true,
                ShowDatabaseOperation = false, CurrentPage = new
                {
                    Title = "Collection and Workshop", Subtitle = "Keyboard and responsive layout verification"
                }
            }
        };
        try
        {
            shell.Show();
            Assert.Equal(640, shell.MinWidth);
            Assert.NotNull(shell.Icon);
            Assert.Contains(shell.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Text == "Stash & Bench");
            Assert.Contains(shell.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Text == "Scale-model collection and workshop organizer");
            Assert.Contains(shell.GetVisualDescendants().OfType<Image>(), image => image.Source is not null);
            using (var icon = Avalonia.Platform.AssetLoader.Open(new Uri("avares://StashAndBench/Assets/app-icon.ico")))
                Assert.True(icon.Length > 0);
            Assert.Equal(800, shell.MinHeight);
            Assert.False(shell.ExtendClientAreaToDecorationsHint);
            foreach (var kind in new[] { "Kit", "Tool", "Consumable", "Maintenance", "Relationship" })
            {
                fixture.StartNewAsync(kind).GetAwaiter().GetResult();
                var editor = fixture.Editor(kind);
                UserControl page = kind switch
                {
                    "Kit" => new KitEditForm(), "Tool" => new ToolEditPage(),
                    "Consumable" => new ConsumableEditPage(), "Maintenance" => new MaintenanceEditPage(),
                    _ => new ToolConsumableRelationshipEditPage()
                };
                page.DataContext = editor;
                shell.FindControl<Border>("PageContentBorder")!.Child = page;
                foreach (var theme in Enum.GetValues<ApplicationTheme>())
                {
                    Assert.True(themes.ApplyTheme(theme).IsSaved);
                    var sections = page.GetLogicalDescendants().OfType<Expander>()
                        .Where(section => section.Classes.Contains("optional")).ToArray();
                    foreach (var section in sections) section.IsExpanded = false;
                    foreach (var width in new[] { 640, 1180, 760, 640 })
                    {
                        if (width == 1180)
                            foreach (var section in sections) section.IsExpanded = true;
                        Resize(width, shell.MinHeight);
                        var footer = page.GetLogicalDescendants().OfType<Border>()
                            .Single(border => border.Classes.Contains("form-actions"));
                        var save = footer.GetLogicalDescendants().OfType<Button>()
                            .Single(button => button.Classes.Contains("save-editor"));
                        var point = save.TranslatePoint(default, page)!.Value;
                        Assert.InRange(point.X, 0, page.Bounds.Width - save.Bounds.Width + 1);
                        Assert.InRange(point.Y, 0, page.Bounds.Height - save.Bounds.Height + 1);
                        foreach (var grid in page.GetLogicalDescendants().OfType<ResponsiveFormGrid>())
                        {
                            if (!grid.IsEffectivelyVisible ||
                                grid.GetLogicalAncestors().OfType<Expander>().Any(section => !section.IsExpanded)) continue;
                            if (grid.Bounds.Width < grid.Breakpoint)
                                Assert.Single(grid.ColumnDefinitions);
                            else Assert.True(grid.ColumnDefinitions.Count >= 2);
                        }
                        foreach (var field in page.GetLogicalDescendants().OfType<Control>()
                            .Where(control => control is TextBox or ComboBox or DatePicker))
                            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(field)),
                                $"{kind}: missing accessible label on {field.GetType().Name}.");
                        if (width == 640 && theme == ApplicationTheme.BootstrapDark)
                        {
                            using var minimum = new RenderTargetBitmap(new PixelSize((int)page.Bounds.Width * 2, (int)page.Bounds.Height * 2), new Vector(192, 192));
                            minimum.Render(page);
                            minimum.Save(Path.Combine(AppContext.BaseDirectory, $"responsive-{kind}-minimum.png"), PngBitmapEncoderOptions.Default);
                        }
                    }

                    foreach (var section in sections) section.IsExpanded = false;
                    // DPI changes pixel density; layout uses logical sizes. Also exercise the
                    // small logical viewport of a 1920x1080 desktop at each scale.
                    foreach (var scale in new[] { 1.25, 1.5, 1.75, 2.0 })
                    {
                        Resize(Math.Max(shell.MinWidth, Math.Floor(1920 / scale)), Math.Max(shell.MinHeight, Math.Floor(960 / scale)));
                        var size = ((Control)shell.Content!).Bounds.Size;
                        using var bitmap = new RenderTargetBitmap(
                            new PixelSize((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale)),
                            new Vector(96 * scale, 96 * scale));
                        bitmap.Render((Visual)shell.Content!);
                        if (scale == 2) bitmap.Save(Path.Combine(AppContext.BaseDirectory,
                            $"responsive-{kind}-{theme}-200.png"), PngBitmapEncoderOptions.Default);
                    }
                }

                Resize(shell.MinWidth, shell.MinHeight);
                // Failed keyboard save retains the draft and puts focus at the first field error.
                var source = page.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
                if (source is not null)
                {
                    SendKey(source, Key.S, KeyModifiers.Control);
                    PumpUntil(() => !Command(editor, "Save").IsRunning);
                    Assert.Contains(page.GetVisualDescendants().OfType<TextBlock>(), text =>
                        text.Classes.Contains("validation") && text.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(text.Text));
                }
            }

            foreach (var theme in Enum.GetValues<ApplicationTheme>())
            {
                themes.ApplyTheme(theme);
                VerifyFilterVisibility(shell, fixture);
            }
            VerifyManagerLayouts(shell, fixture);
            VerifyPageAccelerators(shell);
            VerifyInventoryKeyboard(shell);
            VerifyInventoryActions(shell);
        }
        finally
        {
            shell.Close();
            themes.ApplyTheme(ApplicationTheme.Light);
        }

        void Resize(double width, double height)
        {
            shell.Width = width;
            shell.Height = height;
            Dispatcher.UIThread.RunJobs();
            shell.UpdateLayout();
        }
    }

    private static void VerifyManagerLayouts(MainWindow shell, Fixture fixture)
    {
        var locations = fixture.Services.GetRequiredService<WorkshopLookupsViewModel>();
        var lookups = fixture.Services.GetRequiredService<LookupsViewModel>();
        locations.InitializeAsync().GetAwaiter().GetResult();
        locations.NewName = "Layout test storage location";
        locations.AddCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        lookups.SelectedLookupType = lookups.LookupTypes.Single(type => type.LookupType == LookupType.Scale);
        lookups.InitializeAsync().GetAwaiter().GetResult();
        lookups.NewName = "1:24";
        lookups.AddCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        UserControl[] pages = [new WorkshopLookupsPage { DataContext = locations }, new LookupsPage { DataContext = lookups }];
        foreach (var page in pages)
        {
            shell.FindControl<Border>("PageContentBorder")!.Child = page;
            shell.Width = 640;
            shell.Height = shell.MinHeight;
            Dispatcher.UIThread.RunJobs();
            shell.UpdateLayout();
            if (page is WorkshopLookupsPage workshopPage)
            {
                Assert.True(workshopPage.FindControl<WheelComboBox>("CompactTypeSelector")!.IsVisible);
                Assert.False(workshopPage.FindControl<Border>("TypeRail")!.IsVisible);
            }
            else
            {
                var merge = Assert.Single(page.GetVisualDescendants().OfType<Button>(),
                    button => ReferenceEquals(button.Command, lookups.MergeScalesCommand));
                Assert.True(merge.IsEffectivelyVisible && merge.IsEnabled);
                Assert.Equal("Merge 1/24 into 1:24", merge.Content);
                var position = merge.TranslatePoint(default, page)!.Value;
                Assert.InRange(position.X, 0, page.Bounds.Width - merge.Bounds.Width + 1);
                Assert.InRange(position.Y, 0, page.Bounds.Height - merge.Bounds.Height + 1);
            }
            var managerTabs = page.GetVisualDescendants().OfType<TabControl>()
                .FirstOrDefault(control => control.Classes.Contains("manager-tabs"));
            if (managerTabs is not null)
            {
                Assert.Equal(0, managerTabs.SelectedIndex);
                managerTabs.SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                shell.UpdateLayout();
            }
            Assert.NotNull(PageKeyboard.GetSaveCommand(page));
            var save = page.GetLogicalDescendants().OfType<Button>().First(button =>
                ReferenceEquals(button.Command, PageKeyboard.GetSaveCommand(page)));
            var savePosition = save.TranslatePoint(default, page)!.Value;
            Assert.InRange(savePosition.Y, 0, page.Bounds.Height - save.Bounds.Height + 1);
            foreach (var input in page.GetLogicalDescendants().OfType<TextBox>())
            {
                Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(input)));
                if (!input.IsEffectivelyVisible || TopLevel.GetTopLevel(input) != shell) continue;
                var point = input.TranslatePoint(default, page)!.Value;
                Assert.True(point.X >= 0 && point.X + input.Bounds.Width <= page.Bounds.Width + 1,
                    $"{page.GetType().Name}: input exceeds narrow page width.");
            }
            using var bitmap = new RenderTargetBitmap(new PixelSize((int)page.Bounds.Width * 2, (int)page.Bounds.Height * 2), new Vector(192, 192));
            bitmap.Render(page);
            bitmap.Save(Path.Combine(AppContext.BaseDirectory, $"responsive-{page.GetType().Name}-minimum.png"), PngBitmapEncoderOptions.Default);
            if (managerTabs is not null)
            {
                managerTabs.SelectedIndex = 0;
                SendKey(page, Key.F2);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(1, managerTabs.SelectedIndex);
                Assert.Contains(page.GetVisualDescendants().OfType<TextBox>(), input =>
                    input.Classes.Contains("edit-focus") && input.IsFocused);
                var name = page.GetVisualDescendants().OfType<TextBox>().First(input => input.Classes.Contains("edit-focus"));
                name.SetCurrentValue(TextBox.TextProperty, "Draft retained through a manager layout change");
                shell.Width = 1180;
                Dispatcher.UIThread.RunJobs();
                shell.UpdateLayout();
                if (page is WorkshopLookupsPage wideWorkshopPage)
                {
                    Assert.False(wideWorkshopPage.FindControl<WheelComboBox>("CompactTypeSelector")!.IsVisible);
                    Assert.True(wideWorkshopPage.FindControl<Border>("TypeRail")!.IsVisible);
                }
                Assert.DoesNotContain(page.GetVisualDescendants().OfType<TabControl>(), control => control.Classes.Contains("manager-tabs"));
                Assert.Contains(name, page.GetVisualDescendants());
                shell.Width = 640;
                Dispatcher.UIThread.RunJobs();
                shell.UpdateLayout();
                managerTabs.SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("Draft retained through a manager layout change", name.Text);
                managerTabs.SelectedIndex = 0;
                SendKey(page, Key.N, KeyModifiers.Control);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(1, managerTabs.SelectedIndex);
                Assert.True(string.IsNullOrEmpty(name.Text));
            }
        }
    }

    private static void VerifyFilterVisibility(MainWindow shell, Fixture fixture)
    {
        foreach (var kind in new[] { "Kits", "Tools", "Consumables", "Maintenance" })
        {
            UserControl page = kind switch
            {
                "Kits" => new KitsPage { DataContext = fixture.Services.GetRequiredService<KitsListViewModel>() },
                "Tools" => new ToolsPage { DataContext = fixture.Services.GetRequiredService<ToolsListViewModel>() },
                "Consumables" => new ConsumablesPage { DataContext = fixture.Services.GetRequiredService<ConsumablesListViewModel>() },
                _ => new MaintenanceDuePage { DataContext = fixture.Services.GetRequiredService<MaintenanceDueViewModel>() }
            };
            shell.FindControl<Border>("PageContentBorder")!.Child = page;
            shell.UpdateLayout();
            var filters = page.FindControl<FilterPanel>("FilterGrid")!;
            Assert.False(filters.IsExpanded);
            var secondary = filters.Children.First(control => !FilterPanel.GetIsPrimary(control));
            Assert.False(secondary.IsVisible);
            FilterPanel.SetActiveValue(secondary, new object());
            Assert.True(secondary.IsVisible);
            FilterPanel.SetActiveValue(secondary, false); // A nullable false means "without external link".
            Assert.True(secondary.IsVisible);
            FilterPanel.SetActiveValue(secondary, null);
            Assert.False(secondary.IsVisible);
            filters.IsExpanded = true;
            Assert.All(filters.Children, control => Assert.True(control.IsVisible));
            filters.IsExpanded = false;
            Assert.False(secondary.IsVisible);
            FilterPanel.SetIsActive(secondary, true);
            Assert.True(secondary.IsVisible);
            FilterPanel.SetIsActive(secondary, false);
            Assert.False(secondary.IsVisible);
            FilterPanel.SetActiveValue(secondary, new object());
            shell.UpdateLayout();
            var combo = secondary.GetVisualDescendants().OfType<ComboBox>().First();
            PageKeyboard.Focus(combo);
            Assert.True(combo.IsFocused);
            FilterPanel.SetActiveValue(secondary, null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(page.FindControl<Grid>("FiltersLayout")!.Children.OfType<Avalonia.Controls.Primitives.ToggleButton>().Single().IsFocused);
            // Long field labels wrap while keeping their input within the filter cell.
            var label = secondary.GetLogicalDescendants().OfType<TextBlock>().First();
            label.Text = "A long category, manufacturer, or maintenance label that needs to wrap";
            filters.IsExpanded = true;
            shell.UpdateLayout();
            Assert.True(label.Bounds.Height > 20);
            filters.IsExpanded = false;
            foreach (var cell in filters.Children.Where(control => !FilterPanel.GetIsPrimary(control)))
                FilterPanel.SetActiveValue(cell, new object());
            shell.UpdateLayout();
            var results = page.FindControl<Control>("CollectionPanel")
                ?? page.GetLogicalDescendants().OfType<Border>().First(border => Grid.GetRow(border) == 2);
            Assert.True(results.Bounds.Height >= 48, $"{kind}: filters must leave room for results at minimum height.");
            var search = page.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(control => control.Classes.Contains("search-input"));
            if (search is not null)
            {
                SendKey(search, Key.F, KeyModifiers.Control);
                Assert.True(search.IsFocused);
            }
        }
    }

    private static void VerifyPageAccelerators(MainWindow shell)
    {
        var search = new TextBox { Text = "select this search", Classes = { "search-input", "initial-focus" } };
        var field = new TextBox();
        var save = new Button { Content = "Save" };
        var page = new StackPanel { Children = { search, field, save } };
        var newCount = 0;
        var editCount = 0;
        var saveCount = 0;
        var draft = new KeyboardDraft();
        page.DataContext = draft;
        field.Bind(TextBox.TextProperty, new Binding(nameof(KeyboardDraft.Amount))
            { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus });
        PageKeyboard.SetIsEnabled(page, true);
        PageKeyboard.SetNewCommand(page, new RelayCommand(() => newCount++));
        PageKeyboard.SetEditCommand(page, new RelayCommand<object?>(_ => editCount++));
        PageKeyboard.SetEditParameter(page, new object());
        save.Command = new RelayCommand(() => { Assert.Equal("12.345", draft.Amount); saveCount++; });
        PageKeyboard.SetSaveCommand(page, save.Command);
        shell.FindControl<Border>("PageContentBorder")!.Child = page;
        Dispatcher.UIThread.RunJobs();
        Assert.True(search.IsFocused);
        field.Focus();
        Assert.True(SendKey(field, Key.F, KeyModifiers.Control).Handled);
        Assert.Equal(search.Text, search.SelectedText);
        SendKey(search, Key.N, KeyModifiers.Control);
        SendKey(search, Key.F2);
        field.Focus();
        field.SetCurrentValue(TextBox.TextProperty, "12.345");
        Assert.NotEqual("12.345", draft.Amount);
        SendKey(field, Key.S, KeyModifiers.Control);
        Assert.Equal(1, newCount);
        Assert.Equal(1, editCount);
        Assert.Equal(1, saveCount);
        PageKeyboard.SetEditParameter(page, null);
        Assert.False(SendKey(search, Key.F2).Handled);
        Assert.False(SendKey(search, Key.B, KeyModifiers.Control).Handled);
        Assert.False(SendKey(search, Key.N, KeyModifiers.Control | KeyModifiers.Shift).Handled);
        save.IsEnabled = false;
        PageKeyboard.SetSaveCommand(page, new RelayCommand(() => saveCount++, () => false));
        SendKey(search, Key.S, KeyModifiers.Control);
        Assert.Equal(1, saveCount);
    }

    private static void VerifyInventoryActions(MainWindow shell)
    {
        using var fixture = new Fixture();
        var navigation = fixture.Services.GetRequiredService<NavigationViewModel>();
        var inventory = fixture.Services.GetRequiredService<InventoryViewModel>();
        navigation.NavigateToPageAsync(NavigationPageKey.Inventory).GetAwaiter().GetResult();
        shell.Width = shell.MinWidth;
        shell.Height = shell.MinHeight;
        var page = new InventoryPage { DataContext = inventory };
        shell.FindControl<Border>("PageContentBorder")!.Child = page;
        Dispatcher.UIThread.RunJobs();
        shell.UpdateLayout();
        var list = page.GetVisualDescendants().OfType<AllItemsView>().Single();
        var grid = list.FindControl<DataGrid>("ItemsGrid")!;
        Assert.True(grid.Columns.Take(4).Sum(column => column.ActualWidth) <= grid.Bounds.Width);
        var add = Assert.IsType<MenuFlyout>(list.FindControl<Button>("AddButton")!.Flyout);
        Assert.True(SendKey(grid, Key.N, KeyModifiers.Control).Handled);
        Assert.True(add.IsOpen);
        var choices = add.Items.OfType<MenuItem>().ToArray();
        Assert.Same(inventory.Tools.NewToolCommand, choices[0].Command);
        Assert.Same(inventory.Materials.NewConsumableCommand, choices[1].Command);
        add.Hide();

        inventory.OpenAsync(new InventoryKey(InventoryScope.Tools, 1)).GetAwaiter().GetResult();
        inventory.Tools.AddConsumableRelationshipCommand.Execute(null);
        PumpUntil(() => inventory.IsLinking);
        Dispatcher.UIThread.RunJobs();
        var link = page.GetVisualDescendants().OfType<ToolConsumableRelationshipEditPage>().Single();
        var search = link.GetVisualDescendants().OfType<TextBox>().Single(box => box.Classes.Contains("search-input"));
        Assert.True(SendKey(search, Key.F, KeyModifiers.Control).Handled);
        Assert.True(SendKey(search, Key.S, KeyModifiers.Control).Handled);
        PumpUntil(() => !inventory.LinkEditor!.SaveCommand.IsRunning);
        Assert.NotNull(inventory.LinkEditor?.CandidateValidationMessage);
        SendKey(search, Key.Escape);
        PumpUntil(() => inventory.CanBrowse);
        Assert.Equal(1, inventory.Tools.SelectedToolDetails?.Id);

        var editor = fixture.Services.GetRequiredService<ToolEditViewModel>();
        editor.StartNewAsync().GetAwaiter().GetResult();
        var form = new ToolEditPage { DataContext = editor };
        shell.FindControl<Border>("PageContentBorder")!.Child = form;
        Dispatcher.UIThread.RunJobs();
        var product = form.GetLogicalDescendants().OfType<Expander>()
            .Single(section => Equals(section.Header, "Product details and condition"));
        Assert.False(product.IsExpanded);
        editor.Name = "Airbrush";
        editor.SelectedCategory = editor.Categories.First();
        editor.QuantityText = "-1";
        editor.SaveCommand.Execute(null);
        PumpUntil(() => product.IsExpanded);
        Assert.Contains(product.GetVisualDescendants().OfType<TextBox>(), input =>
            input.Text == "-1" && input.IsEffectivelyVisible);
        editor.QuantityText = "1";
        editor.OriginalCostAmountText = "-10";
        editor.SaveCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        var original = form.GetVisualDescendants().OfType<TextBox>().Single(input => input.Text == "-10");
        Assert.True(original.IsFocused);
        editor.OriginalCostAmountText = null;
        editor.CostEurText = "-20";
        Assert.True(SendKey(original, Key.S, KeyModifiers.Control).Handled);
        Dispatcher.UIThread.RunJobs();
        Assert.True(form.GetVisualDescendants().OfType<TextBox>().Single(input => input.Text == "-20").IsFocused);
        editor.EndSession();

        var material = fixture.Services.GetRequiredService<ConsumableEditViewModel>();
        material.StartNewAsync().GetAwaiter().GetResult();
        var materialForm = new ConsumableEditPage { DataContext = material };
        shell.FindControl<Border>("PageContentBorder")!.Child = materialForm;
        Dispatcher.UIThread.RunJobs();
        material.Name = "Masking tape";
        material.SelectedCategory = material.Categories.First();
        material.SelectedTrackingMode = material.TrackingModes.Single(mode =>
            mode.TrackingMode == Domain.Enums.ConsumableTrackingMode.ApproximateLevel);
        material.SelectedApproximateLevel = material.ApproximateLevels.First();
        material.PackageSizeText = "-30";
        material.SaveAndAddAnotherCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(materialForm.GetVisualDescendants().OfType<TextBox>()
            .Single(input => input.Text == "-30" && input.IsEffectivelyVisible).IsFocused);
        material.EndSession();
    }

    private static void VerifyInventoryKeyboard(MainWindow shell)
    {
        var row = new { Name = "Keyboard-selected record" };
        var grid = new DataGrid { ItemsSource = new[] { row }, SelectedItem = row, IsReadOnly = true };
        var detailAction = new Button { Content = "Edit selected record" };
        var details = new Border { Child = detailAction, IsVisible = false };
        var page = new Grid { Children = { grid, details } };
        var command = new AsyncRelayCommand<object?>(_ => Task.CompletedTask);
        InventoryKeyboard.Attach(page, grid, details, () => command, () => true,
            () => { grid.IsVisible = false; details.IsVisible = true; },
            () => { grid.IsVisible = true; details.IsVisible = false; });
        shell.FindControl<Border>("PageContentBorder")!.Child = page;
        shell.UpdateLayout();
        grid.Focus();
        Assert.True(SendKey(grid, Key.Enter).Handled);
        Assert.True(details.IsVisible);
        Assert.True(detailAction.IsFocused);
        SendKey(detailAction, Key.F6);
        Assert.True(grid.IsVisible);
        Assert.True(grid.IsFocused);
        SendKey(grid, Key.F6);
        Assert.True(detailAction.IsFocused);
        SendKey(detailAction, Key.Escape);
        Assert.True(grid.IsFocused);
        grid.SelectedItem = null;
        SendKey(grid, Key.Enter);
        Assert.False(details.IsVisible);
    }

    private static KeyEventArgs SendKey(Control source, Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        var args = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers };
        source.RaiseEvent(args);
        Dispatcher.UIThread.RunJobs();
        return args;
    }

    private static void PumpUntil(Func<bool> condition)
    {
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Yield();
        }
        Assert.True(condition());
    }

    private sealed class KeyboardDraft
    {
        public string? Amount { get; set; }
    }
}
