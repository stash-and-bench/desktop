using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.UI;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class NavigationViewModel : ViewModelBase
{
    private readonly KitEditViewModel _addKit;
    private readonly IUserDialogService _dialogs;
    private readonly KitsListViewModel _kits;
    private readonly SummaryViewModel _summary;
    private readonly ToolsListViewModel _tools;
    private readonly ToolEditViewModel _toolEditor;
    private readonly ToolCategoriesViewModel _toolCategories;
    private readonly MaintenanceEditViewModel _maintenanceEditor;
    private readonly MaintenanceDueViewModel _maintenanceDue;
    private readonly ConsumablesListViewModel _consumables;
    private readonly ConsumableEditViewModel _consumableEditor;
    private readonly ConsumableCategoriesViewModel _consumableCategories;
    private readonly ToolConsumableRelationshipEditViewModel _relationshipEditor;
    private bool _keepEditorStateOnNextSelection;
    private bool _isUpdatingSelection;

    [ObservableProperty]
    private PageViewModelBase? currentPage;

    [ObservableProperty]
    private NavigationItemViewModel? selectedItem;

    [ObservableProperty]
    private NavigationItemViewModel? selectedPrimaryItem;

    [ObservableProperty]
    private NavigationItemViewModel? selectedToolItem;

    [ObservableProperty]
    private NavigationItemViewModel? selectedWorkshopItem;

    public NavigationViewModel(
        KitsListViewModel kits,
        SummaryViewModel summary,
        KitEditViewModel addKit,
        LookupsViewModel lookups,
        ToolsListViewModel tools,
        ToolEditViewModel toolEditor,
        ToolCategoriesViewModel toolCategories,
        MaintenanceEditViewModel maintenanceEditor,
        MaintenanceDueViewModel maintenanceDue,
        ConsumablesListViewModel consumables,
        ConsumableEditViewModel consumableEditor,
        ConsumableCategoriesViewModel consumableCategories,
        ToolConsumableRelationshipEditViewModel relationshipEditor,
        ImportViewModel import,
        ExportViewModel export,
        BackupViewModel backup,
        SettingsViewModel settings,
        IUserDialogService dialogs)
    {
        _kits = kits;
        _summary = summary;
        _addKit = addKit;
        _tools = tools;
        _toolEditor = toolEditor;
        _toolCategories = toolCategories;
        _maintenanceEditor = maintenanceEditor;
        _maintenanceDue = maintenanceDue;
        _consumables = consumables;
        _consumableEditor = consumableEditor;
        _consumableCategories = consumableCategories;
        _relationshipEditor = relationshipEditor;
        _dialogs = dialogs;

        _kits.NewKitRequested += OnNewKitRequested;
        _kits.EditKitRequested += OnEditKitRequested;
        _addKit.Saved += OnKitSaved;
        _addKit.CancelRequested += OnEditCanceled;
        _tools.NewToolRequested += OnNewToolRequested;
        _tools.EditToolRequested += OnEditToolRequested;
        _tools.ManageCategoriesRequested += OnManageCategoriesRequested;
        _tools.AddMaintenanceRequested += OnAddMaintenanceRequested;
        _tools.EditMaintenanceRequested += OnEditMaintenanceRequested;
        _tools.AddConsumableRelationshipRequested +=
            OnAddConsumableRelationshipRequested;
        _tools.EditConsumableRelationshipRequested +=
            OnEditConsumableRelationshipRequested;
        _tools.OpenConsumableRequested += OnToolConsumableOpenRequested;
        _toolEditor.Saved += OnToolSaved;
        _toolEditor.CancelRequested += OnToolEditCanceled;
        _toolCategories.CloseRequested += OnToolCategoriesClosed;
        _maintenanceEditor.Saved += OnMaintenanceSaved;
        _maintenanceEditor.CancelRequested += OnMaintenanceEditCanceled;
        _maintenanceDue.OpenToolRequested += OnMaintenanceDueToolRequested;
        _consumables.NewConsumableRequested += OnNewConsumableRequested;
        _consumables.EditConsumableRequested += OnEditConsumableRequested;
        _consumables.ManageCategoriesRequested +=
            OnManageConsumableCategoriesRequested;
        _consumables.AddToolRelationshipRequested +=
            OnAddToolRelationshipRequested;
        _consumables.EditToolRelationshipRequested +=
            OnEditToolRelationshipRequested;
        _consumables.OpenToolRequested += OnConsumableToolOpenRequested;
        _consumableEditor.Saved += OnConsumableSaved;
        _consumableEditor.CancelRequested += OnConsumableEditCanceled;
        _consumableCategories.CloseRequested += OnConsumableCategoriesClosed;
        _relationshipEditor.Saved += OnRelationshipSaved;
        _relationshipEditor.CancelRequested += OnRelationshipCanceled;
        _summary.OpenWorkshopViewRequested +=
            OnWorkshopSummaryViewRequested;
        import.ImportCompleted += OnImportCompleted;

        PrimaryItems = new ObservableCollection<NavigationItemViewModel>
        {
            new("Kits", FluentIconData.Kits, NavigationPageKey.Kits, kits),
            new("Summary", FluentIconData.Summary, NavigationPageKey.Summary, summary),
            new("Add Kit", FluentIconData.Add, NavigationPageKey.AddKit, addKit),
            new("Lookups", FluentIconData.Lookups, NavigationPageKey.Lookups, lookups)
        };

        WorkshopItems = new ObservableCollection<NavigationItemViewModel>
        {
            new("Tools", FluentIconData.Tools, NavigationPageKey.Tools, tools),
            new(
                "Consumables",
                FluentIconData.Consumables,
                NavigationPageKey.Consumables,
                consumables),
            new(
                "Maintenance Due",
                FluentIconData.Maintenance,
                NavigationPageKey.MaintenanceDue,
                maintenanceDue),
            new(
                "Low Stock",
                FluentIconData.Consumables,
                NavigationPageKey.LowStock,
                consumables)
        };

        ToolItems = new ObservableCollection<NavigationItemViewModel>
        {
            new("Import", FluentIconData.Import, NavigationPageKey.Import, import),
            new("Export", FluentIconData.Export, NavigationPageKey.Export, export),
            new("Backup", FluentIconData.Backup, NavigationPageKey.Backup, backup),
            new("Settings", FluentIconData.Settings, NavigationPageKey.Settings, settings)
        };

        SelectedPrimaryItem = PrimaryItems[0];
    }

    public ObservableCollection<NavigationItemViewModel> PrimaryItems { get; }

    public ObservableCollection<NavigationItemViewModel> WorkshopItems { get; }

    public ObservableCollection<NavigationItemViewModel> ToolItems { get; }

    [RelayCommand]
    private void NavigateToKits()
    {
        NavigateTo(NavigationPageKey.Kits);
    }

    [RelayCommand]
    private void NavigateToSummary()
    {
        NavigateTo(NavigationPageKey.Summary);
    }

    [RelayCommand]
    private void NavigateToAddKit()
    {
        _keepEditorStateOnNextSelection = true;
        RunNavigationTask(() => _addKit.StartNewAsync(), "Could not open kit editor");
        NavigateTo(NavigationPageKey.AddKit);
    }

    [RelayCommand]
    private void NavigateToLookups()
    {
        NavigateTo(NavigationPageKey.Lookups);
    }

    [RelayCommand]
    private void NavigateToTools()
    {
        NavigateTo(NavigationPageKey.Tools);
    }

    [RelayCommand]
    private void NavigateToConsumables()
    {
        NavigateTo(NavigationPageKey.Consumables);
    }

    [RelayCommand]
    private void NavigateToMaintenanceDue()
    {
        NavigateTo(NavigationPageKey.MaintenanceDue);
    }

    [RelayCommand]
    private void NavigateToLowStock()
    {
        NavigateTo(NavigationPageKey.LowStock);
    }

    [RelayCommand]
    private void NavigateToExport()
    {
        NavigateTo(NavigationPageKey.Export);
    }

    [RelayCommand]
    private void NavigateToImport()
    {
        NavigateTo(NavigationPageKey.Import);
    }

    [RelayCommand]
    private void NavigateToBackup()
    {
        NavigateTo(NavigationPageKey.Backup);
    }

    [RelayCommand]
    private void NavigateToSettings()
    {
        NavigateTo(NavigationPageKey.Settings);
    }

    partial void OnSelectedPrimaryItemChanged(NavigationItemViewModel? value)
    {
        if (value is not null && !_isUpdatingSelection)
        {
            SelectItem(
                value,
                clearPrimarySelection: false,
                clearWorkshopSelection: true,
                clearToolSelection: true);
        }
    }

    partial void OnSelectedWorkshopItemChanged(NavigationItemViewModel? value)
    {
        if (value is not null && !_isUpdatingSelection)
        {
            SelectItem(
                value,
                clearPrimarySelection: true,
                clearWorkshopSelection: false,
                clearToolSelection: true);
        }
    }

    partial void OnSelectedToolItemChanged(NavigationItemViewModel? value)
    {
        if (value is not null && !_isUpdatingSelection)
        {
            SelectItem(
                value,
                clearPrimarySelection: true,
                clearWorkshopSelection: true,
                clearToolSelection: false);
        }
    }

    private void NavigateTo(NavigationPageKey pageKey)
    {
        var primaryItem = PrimaryItems.FirstOrDefault(navigationItem => navigationItem.PageKey == pageKey);
        if (primaryItem is not null)
        {
            SelectItem(
                primaryItem,
                clearPrimarySelection: false,
                clearWorkshopSelection: true,
                clearToolSelection: true);
            return;
        }

        var workshopItem = WorkshopItems.FirstOrDefault(
            navigationItem => navigationItem.PageKey == pageKey);
        if (workshopItem is not null)
        {
            SelectItem(
                workshopItem,
                clearPrimarySelection: true,
                clearWorkshopSelection: false,
                clearToolSelection: true);
            return;
        }

        var toolItem = ToolItems.FirstOrDefault(navigationItem => navigationItem.PageKey == pageKey);
        if (toolItem is not null)
        {
            SelectItem(
                toolItem,
                clearPrimarySelection: true,
                clearWorkshopSelection: true,
                clearToolSelection: false);
        }
    }

    private void SelectItem(
        NavigationItemViewModel item,
        bool clearPrimarySelection,
        bool clearWorkshopSelection,
        bool clearToolSelection)
    {
        _isUpdatingSelection = true;
        try
        {
            if (clearPrimarySelection)
            {
                SelectedPrimaryItem = null;
            }
            else
            {
                SelectedPrimaryItem = item;
            }

            if (clearToolSelection)
            {
                SelectedToolItem = null;
            }
            else
            {
                SelectedToolItem = item;
            }

            if (clearWorkshopSelection)
            {
                SelectedWorkshopItem = null;
            }
            else
            {
                SelectedWorkshopItem = item;
            }

            SelectedItem = item;
        }
        finally
        {
            _isUpdatingSelection = false;
        }

        CurrentPage = item.Page;
        OnPageSelected(item);
    }

    private void OnPageSelected(NavigationItemViewModel item)
    {
        switch (item.Page)
        {
            case KitsListViewModel:
                RunNavigationTask(() => _kits.InitializeAsync(), "Could not load kits");
                break;
            case SummaryViewModel:
                RunNavigationTask(() => _summary.InitializeAsync(), "Could not load summary");
                break;
            case LookupsViewModel lookups:
                RunNavigationTask(() => lookups.InitializeAsync(), "Could not load lookups");
                break;
            case ToolsListViewModel:
                RunNavigationTask(() => _tools.InitializeAsync(), "Could not load tools");
                break;
            case MaintenanceDueViewModel:
                RunNavigationTask(
                    () => _maintenanceDue.InitializeAsync(),
                    "Could not load maintenance due");
                break;
            case ConsumablesListViewModel
                when item.PageKey == NavigationPageKey.LowStock:
                RunNavigationTask(
                    () => _consumables.ShowLowStockViewAsync(),
                    "Could not load low-stock consumables");
                break;
            case ConsumablesListViewModel:
                RunNavigationTask(
                    () => _consumables.InitializeAsync(),
                    "Could not load consumables");
                break;
            case BackupViewModel backup:
                RunNavigationTask(backup.InitializeAsync, "Could not load backups");
                break;
            case KitEditViewModel when _keepEditorStateOnNextSelection:
                _keepEditorStateOnNextSelection = false;
                break;
            case KitEditViewModel:
                RunNavigationTask(() => _addKit.StartNewAsync(), "Could not open kit editor");
                break;
        }
    }

    private async void OnWorkshopSummaryViewRequested(
        object? sender,
        WorkshopSummaryNavigationTarget target)
    {
        try
        {
            switch (target)
            {
                case WorkshopSummaryNavigationTarget.ActiveTools:
                    await _tools.ShowActiveToolsAsync();
                    NavigateTo(NavigationPageKey.Tools);
                    break;
                case WorkshopSummaryNavigationTarget.MaintenanceDue:
                    NavigateTo(NavigationPageKey.MaintenanceDue);
                    break;
                case WorkshopSummaryNavigationTarget.BrokenTools:
                    await _tools.ShowStatusAsync(ToolStatus.Broken);
                    NavigateTo(NavigationPageKey.Tools);
                    break;
                case WorkshopSummaryNavigationTarget.LowStockConsumables:
                    NavigateTo(NavigationPageKey.LowStock);
                    break;
                case WorkshopSummaryNavigationTarget.OutOfStockConsumables:
                    await _consumables.ShowStockStateAsync(
                        ConsumableStockState.OutOfStock);
                    NavigateTo(NavigationPageKey.Consumables);
                    break;
                case WorkshopSummaryNavigationTarget.ExpiredConsumables:
                    await _consumables.ShowExpirationStateAsync(
                        ConsumableExpirationState.Expired);
                    NavigateTo(NavigationPageKey.Consumables);
                    break;
                case WorkshopSummaryNavigationTarget.ExpiringSoonConsumables:
                    await _consumables.ShowExpirationStateAsync(
                        ConsumableExpirationState.ExpiringSoon);
                    NavigateTo(NavigationPageKey.Consumables);
                    break;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync(
                "Could not open Workshop summary view",
                ex);
        }
    }

    private async void OnNewToolRequested(object? sender, EventArgs e)
    {
        try
        {
            await _toolEditor.StartNewAsync();
            ShowWorkshopSubPage(_toolEditor);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not open tool editor", ex);
        }
    }

    private async void OnEditToolRequested(object? sender, int toolId)
    {
        try
        {
            await _toolEditor.LoadForEditAsync(toolId);
            ShowWorkshopSubPage(_toolEditor);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not open tool editor", ex);
        }
    }

    private async void OnManageCategoriesRequested(object? sender, EventArgs e)
    {
        try
        {
            await _toolCategories.InitializeAsync();
            ShowWorkshopSubPage(_toolCategories);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not open tool categories", ex);
        }
    }

    private async void OnAddMaintenanceRequested(object? sender, int toolId)
    {
        try
        {
            if (await _maintenanceEditor.StartNewAsync(toolId))
            {
                ShowWorkshopSubPage(_maintenanceEditor);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not add maintenance", ex);
        }
    }

    private async void OnEditMaintenanceRequested(object? sender, int recordId)
    {
        try
        {
            if (await _maintenanceEditor.LoadForEditAsync(recordId))
            {
                ShowWorkshopSubPage(_maintenanceEditor);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not edit maintenance", ex);
        }
    }

    private async void OnAddConsumableRelationshipRequested(
        object? sender,
        int toolId)
    {
        try
        {
            await _relationshipEditor.StartAddForToolAsync(
                toolId,
                _tools.SelectedToolDetails?.Name ?? "Selected tool");
            ShowWorkshopSubPage(
                _relationshipEditor,
                NavigationPageKey.Tools);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync(
                "Could not add consumable relationship",
                ex);
        }
    }

    private void OnEditConsumableRelationshipRequested(
        object? sender,
        ToolConsumableRelationshipDto relationship)
    {
        _relationshipEditor.StartEdit(
            relationship,
            RelationshipEditorOrigin.Tool);
        ShowWorkshopSubPage(
            _relationshipEditor,
            NavigationPageKey.Tools);
    }

    private async void OnToolConsumableOpenRequested(
        object? sender,
        int consumableId)
    {
        try
        {
            NavigateTo(NavigationPageKey.Consumables);
            await _consumables.OpenConsumableDetailsAsync(consumableId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync(
                "Could not open consumable details",
                ex);
        }
    }

    private async void OnAddToolRelationshipRequested(
        object? sender,
        int consumableId)
    {
        try
        {
            await _relationshipEditor.StartAddForConsumableAsync(
                consumableId,
                _consumables.SelectedConsumableDetails?.Name
                    ?? "Selected consumable");
            ShowWorkshopSubPage(
                _relationshipEditor,
                NavigationPageKey.Consumables);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync(
                "Could not add tool relationship",
                ex);
        }
    }

    private void OnEditToolRelationshipRequested(
        object? sender,
        ToolConsumableRelationshipDto relationship)
    {
        _relationshipEditor.StartEdit(
            relationship,
            RelationshipEditorOrigin.Consumable);
        ShowWorkshopSubPage(
            _relationshipEditor,
            NavigationPageKey.Consumables);
    }

    private async void OnConsumableToolOpenRequested(
        object? sender,
        int toolId)
    {
        try
        {
            NavigateTo(NavigationPageKey.Tools);
            await _tools.OpenToolDetailsAsync(toolId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync(
                "Could not open tool details",
                ex);
        }
    }

    private async void OnRelationshipSaved(
        object? sender,
        ToolConsumableRelationshipSavedEventArgs e)
    {
        try
        {
            if (e.Origin == RelationshipEditorOrigin.Tool)
            {
                NavigateTo(NavigationPageKey.Tools);
                await _tools.OpenToolDetailsAsync(e.ToolId);
            }
            else
            {
                NavigateTo(NavigationPageKey.Consumables);
                await _consumables.OpenConsumableDetailsAsync(e.ConsumableId);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync(
                "Could not reopen relationship details",
                ex);
        }
    }

    private async void OnRelationshipCanceled(
        object? sender,
        ToolConsumableRelationshipCanceledEventArgs e)
    {
        try
        {
            if (e.Origin == RelationshipEditorOrigin.Tool)
            {
                NavigateTo(NavigationPageKey.Tools);
                if (e.ToolId > 0)
                {
                    await _tools.OpenToolDetailsAsync(e.ToolId);
                }
            }
            else
            {
                NavigateTo(NavigationPageKey.Consumables);
                if (e.ConsumableId > 0)
                {
                    await _consumables.OpenConsumableDetailsAsync(
                        e.ConsumableId);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync(
                "Could not reopen relationship details",
                ex);
        }
    }

    private async void OnToolSaved(object? sender, int toolId)
    {
        try
        {
            NavigateTo(NavigationPageKey.Tools);
            await _tools.ReloadAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reload tools", ex);
        }
    }

    private void OnToolEditCanceled(object? sender, EventArgs e)
    {
        NavigateTo(NavigationPageKey.Tools);
    }

    private async void OnMaintenanceSaved(object? sender, int toolId)
    {
        try
        {
            NavigateTo(NavigationPageKey.Tools);
            await _tools.ReloadAsync();
            await _tools.OpenToolDetailsAsync(toolId);
            await _maintenanceDue.ReloadAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reload maintenance", ex);
        }
    }

    private async void OnMaintenanceEditCanceled(object? sender, int toolId)
    {
        try
        {
            NavigateTo(NavigationPageKey.Tools);
            await _tools.OpenToolDetailsAsync(toolId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reopen tool details", ex);
        }
    }

    private async void OnMaintenanceDueToolRequested(object? sender, int toolId)
    {
        try
        {
            NavigateTo(NavigationPageKey.Tools);
            await _tools.OpenToolDetailsAsync(toolId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not open tool details", ex);
        }
    }

    private async void OnNewConsumableRequested(object? sender, EventArgs e)
    {
        try
        {
            await _consumableEditor.StartNewAsync();
            ShowWorkshopSubPage(
                _consumableEditor,
                NavigationPageKey.Consumables);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not add consumable", ex);
        }
    }

    private async void OnEditConsumableRequested(object? sender, int consumableId)
    {
        try
        {
            if (await _consumableEditor.LoadForEditAsync(consumableId))
            {
                ShowWorkshopSubPage(
                    _consumableEditor,
                    NavigationPageKey.Consumables);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not edit consumable", ex);
        }
    }

    private async void OnManageConsumableCategoriesRequested(
        object? sender,
        EventArgs e)
    {
        try
        {
            await _consumableCategories.InitializeAsync();
            ShowWorkshopSubPage(
                _consumableCategories,
                NavigationPageKey.Consumables);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync(
                "Could not open consumable categories",
                ex);
        }
    }

    private async void OnConsumableSaved(object? sender, int consumableId)
    {
        try
        {
            NavigateTo(NavigationPageKey.Consumables);
            await _consumables.ReloadAsync();
            await _consumables.OpenConsumableDetailsAsync(consumableId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reload consumables", ex);
        }
    }

    private void OnConsumableEditCanceled(object? sender, EventArgs e)
    {
        NavigateTo(NavigationPageKey.Consumables);
    }

    private async void OnConsumableCategoriesClosed(object? sender, EventArgs e)
    {
        try
        {
            NavigateTo(NavigationPageKey.Consumables);
            await _consumables.ReloadAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reload consumables", ex);
        }
    }

    private async void OnToolCategoriesClosed(object? sender, EventArgs e)
    {
        try
        {
            NavigateTo(NavigationPageKey.Tools);
            await _tools.ReloadAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reload tools", ex);
        }
    }

    private void ShowWorkshopSubPage(
        PageViewModelBase page,
        NavigationPageKey ownerPageKey = NavigationPageKey.Tools)
    {
        var owner = WorkshopItems.First(
            item => item.PageKey == ownerPageKey);
        _isUpdatingSelection = true;
        try
        {
            SelectedPrimaryItem = null;
            SelectedToolItem = null;
            SelectedWorkshopItem = owner;
            SelectedItem = owner;
        }
        finally
        {
            _isUpdatingSelection = false;
        }

        CurrentPage = page;
    }

    private async void OnNewKitRequested(object? sender, EventArgs e)
    {
        try
        {
            _keepEditorStateOnNextSelection = true;
            await _addKit.StartNewAsync();
            NavigateTo(NavigationPageKey.AddKit);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not open kit editor", ex);
        }
    }

    private async void OnEditKitRequested(object? sender, int kitId)
    {
        try
        {
            _keepEditorStateOnNextSelection = true;
            await _addKit.LoadForEditAsync(kitId);
            NavigateTo(NavigationPageKey.AddKit);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not open kit editor", ex);
        }
    }

    private async void OnKitSaved(object? sender, int kitId)
    {
        try
        {
            NavigateTo(NavigationPageKey.Kits);
            await _kits.ReloadAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reload kits", ex);
        }
    }

    private void OnEditCanceled(object? sender, EventArgs e)
    {
        NavigateTo(NavigationPageKey.Kits);
    }

    private async void OnImportCompleted(object? sender, EventArgs e)
    {
        try
        {
            await _kits.ReloadAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reload kits after import", ex);
        }
    }

    private void RunNavigationTask(Func<Task> action, string title)
    {
        _ = RunNavigationTaskAsync(action, title);
    }

    private async Task RunNavigationTaskAsync(Func<Task> action, string title)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await ShowNavigationErrorAsync(title, ex);
        }
    }

    private Task ShowNavigationErrorAsync(string title, Exception exception)
    {
        return _dialogs.ShowErrorAsync(
            title,
            "The requested page or record could not be opened. Try again.",
            exception);
    }
}
