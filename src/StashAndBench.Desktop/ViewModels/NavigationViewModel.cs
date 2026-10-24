using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;
using StashAndBench.Desktop.UI;
using StashAndBench.Domain.Enums;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class NavigationViewModel : ViewModelBase
{
    private readonly KitEditViewModel _addKit;
    private readonly IUserDialogService _dialogs;
    private readonly KitsListViewModel _kits;
    private readonly SummaryViewModel _summary;
    private readonly LookupsViewModel _lookups;
    private readonly ToolsListViewModel _tools;
    private readonly ToolEditViewModel _toolEditor;
    private readonly ToolCategoriesViewModel _toolCategories;
    private readonly MaintenanceEditViewModel _maintenanceEditor;
    private readonly MaintenanceDueViewModel _maintenanceDue;
    private readonly ConsumablesListViewModel _consumables;
    private readonly ConsumableEditViewModel _consumableEditor;
    private readonly ConsumableCategoriesViewModel _consumableCategories;
    private readonly ToolConsumableRelationshipEditViewModel _relationshipEditor;
    private readonly StorageLocationsViewModel _storageLocations;
    private EditorViewModelBase? _locationReturnEditor;
    private NavigationItemViewModel? _locationReturnOwner;
    private long _navigationVersion;
    private EditorViewModelBase? _openingEditor;
    private bool _confirmingDeparture;
    private bool _isUpdatingSelection;
    private readonly Stack<RelationshipReturnTarget> _relationshipTrail = new();

    private sealed record RelationshipReturnTarget(NavigationPageKey Page, int Id, string Name);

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

    [ObservableProperty]
    private NavigationItemViewModel? selectedSettingsItem;

    [ObservableProperty]
    private bool isSettingsExpanded;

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
        StorageLocationsViewModel storageLocations,
        ImportViewModel import,
        ExportViewModel export,
        BackupViewModel backup,
        SettingsViewModel settings,
        IUserDialogService dialogs)
    {
        _kits = kits;
        _summary = summary;
        _lookups = lookups;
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
        _storageLocations = storageLocations;
        _dialogs = dialogs;

        _lookups.LookupChanged += RefreshLookupConsumersAsync;
        _storageLocations.LocationsChanged += RefreshStorageLocationConsumersAsync;
        _storageLocations.CloseRequested += OnStorageLocationsClosed;
        _toolEditor.ManageStorageLocationsRequested += OnManageStorageLocationsRequested;
        _consumableEditor.ManageStorageLocationsRequested += OnManageStorageLocationsRequested;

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
        _toolCategories.CategoriesChanged += () => _maintenanceDue.ReloadAsync();
        _maintenanceEditor.Saved += OnMaintenanceSaved;
        _maintenanceEditor.CancelRequested += OnMaintenanceEditCanceled;
        _maintenanceDue.OpenToolRequested += OnMaintenanceDueToolRequested;
        _maintenanceDue.AddMaintenanceRequested += OnAddMaintenanceRequested;
        _consumables.NewConsumableRequested += OnNewConsumableRequested;
        _consumables.EditConsumableRequested += OnEditConsumableRequested;
        _consumables.ManageCategoriesRequested +=
            OnManageConsumableCategoriesRequested;
        _consumables.AddToolRelationshipRequested +=
            OnAddToolRelationshipRequested;
        _consumables.EditToolRelationshipRequested +=
            OnEditToolRelationshipRequested;
        _consumables.OpenToolRequested += OnConsumableToolOpenRequested;
        _tools.RelationshipBackRequested += OnRelationshipBackRequested;
        _consumables.RelationshipBackRequested += OnRelationshipBackRequested;
        _consumableEditor.Saved += OnConsumableSaved;
        _consumableEditor.CancelRequested += OnConsumableEditCanceled;
        _consumableCategories.CloseRequested += OnConsumableCategoriesClosed;
        _relationshipEditor.Saved += OnRelationshipSaved;
        _relationshipEditor.CancelRequested += OnRelationshipCanceled;
        _summary.OpenWorkshopViewRequested +=
            OnWorkshopSummaryViewRequested;
        _summary.OpenKitViewRequested += OnKitSummaryViewRequested;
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
                consumables),
            new("Storage Locations", FluentIconData.StorageLocations,
                NavigationPageKey.StorageLocations, storageLocations)
        };

        ToolItems = new ObservableCollection<NavigationItemViewModel>
        {
            new("Import", FluentIconData.Import, NavigationPageKey.Import, import),
            new("Export", FluentIconData.Export, NavigationPageKey.Export, export),
            new("Backup", FluentIconData.Backup, NavigationPageKey.Backup, backup)
        };

        SettingsItems = new ObservableCollection<NavigationItemViewModel>
        {
            new("Themes", FluentIconData.Settings, NavigationPageKey.Settings, settings),
            new("Local currency", FluentIconData.Currency, NavigationPageKey.SettingsCurrency, settings),
            new("Preference storage", FluentIconData.Backup, NavigationPageKey.SettingsStorage, settings)
        };

        SelectedPrimaryItem = PrimaryItems[0];
    }

    public ObservableCollection<NavigationItemViewModel> PrimaryItems { get; }

    public ObservableCollection<NavigationItemViewModel> WorkshopItems { get; }

    public ObservableCollection<NavigationItemViewModel> ToolItems { get; }

    public ObservableCollection<NavigationItemViewModel> SettingsItems { get; }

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
            SelectItem(value);
        }
    }

    partial void OnSelectedWorkshopItemChanged(NavigationItemViewModel? value)
    {
        if (value is not null && !_isUpdatingSelection)
        {
            SelectItem(value);
        }
    }

    partial void OnSelectedToolItemChanged(NavigationItemViewModel? value)
    {
        if (value is not null && !_isUpdatingSelection)
        {
            SelectItem(value);
        }
    }

    partial void OnSelectedSettingsItemChanged(NavigationItemViewModel? value)
    {
        if (value is not null && !_isUpdatingSelection)
        {
            SelectItem(value);
        }
    }

    private void NavigateTo(NavigationPageKey pageKey)
    {
        var item = PrimaryItems.Concat(WorkshopItems).Concat(ToolItems).Concat(SettingsItems)
            .FirstOrDefault(x => x.PageKey == pageKey);
        if (item is not null) SelectItem(item);
    }

    private void SelectItem(NavigationItemViewModel item)
    {
        RestoreSelection();
        RunNavigationTask(() => NavigateToPageAsync(item.PageKey), "Could not open page");
    }

    private void RestoreSelection()
    {
        _isUpdatingSelection = true;
        try
        {
            SelectedPrimaryItem = PrimaryItems.Contains(SelectedItem!) ? SelectedItem : null;
            SelectedWorkshopItem = WorkshopItems.Contains(SelectedItem!) ? SelectedItem : null;
            SelectedToolItem = ToolItems.Contains(SelectedItem!) ? SelectedItem : null;
            SelectedSettingsItem = SettingsItems.Contains(SelectedItem!) ? SelectedItem : null;
            if (SelectedSettingsItem is not null) IsSettingsExpanded = true;
        }
        finally
        {
            _isUpdatingSelection = false;
        }
    }

    public async Task<bool> NavigateToPageAsync(NavigationPageKey key)
    {
        if (key == NavigationPageKey.StorageLocations) return await OpenStorageLocationsAsync();
        var item = PrimaryItems.Concat(WorkshopItems).Concat(ToolItems).Concat(SettingsItems)
            .First(x => x.PageKey == key);
        var opened = await TransitionAsync(item.Page, item,
            key switch
            {
                NavigationPageKey.AddKit => () => _addKit.StartNewAsync(),
                NavigationPageKey.Kits => async () => { await _kits.ReloadAsync(); return true; },
                NavigationPageKey.Summary => async () => { await _summary.InitializeAsync(); return true; },
                // Related Workshop data can change while this singleton page is away,
                // including guarded saves that suppress normal Saved navigation events.
                NavigationPageKey.Tools => async () => { await _tools.ReloadAsync(); return true; },
                _ => null
            });
        if (opened && item.Page is SettingsViewModel settings)
        {
            settings.RequestedSection = key switch
            {
                NavigationPageKey.SettingsCurrency => SettingsSection.LocalCurrency,
                NavigationPageKey.SettingsStorage => SettingsSection.PreferenceStorage,
                _ => SettingsSection.Themes
            };
        }
        return opened;
    }

    public Task<bool> OpenKitAsync(int? kitId = null) => OpenEditorAsync(_addKit,
        () => kitId.HasValue ? _addKit.LoadForEditAsync(kitId.Value) : _addKit.StartNewAsync(),
        NavigationPageKey.AddKit);

    private Task<bool> OpenWorkshopViewAsync(NavigationPageKey key, Func<Task> load)
    {
        var item = WorkshopItems.First(x => x.PageKey == key);
        return TransitionAsync(item.Page, item, async () => { await load(); return true; });
    }

    public Task<bool> OpenKitSummaryViewAsync(ModelKitListQuery query)
    {
        var item = PrimaryItems.First(x => x.PageKey == NavigationPageKey.Kits);
        return TransitionAsync(_kits, item, async () => { await _kits.ShowSummaryAsync(query); return true; });
    }

    private void OnKitSummaryViewRequested(object? sender, ModelKitListQuery query) =>
        RunNavigationTask(() => OpenKitSummaryViewAsync(query), "Could not open kit summary view");

    private async Task<bool> TransitionAsync(PageViewModelBase page,
        NavigationItemViewModel owner, Func<Task<bool>>? load = null,
        bool preserveRelationshipTrail = false)
    {
        if (_confirmingDeparture || DepartureEditor is { IsDecisionPending: true }
            || CurrentPage == _storageLocations && _storageLocations.IsBusy) return false;
        var version = ++_navigationVersion;
        _openingEditor?.EndSession();
        _openingEditor = null;
        if (ReferenceEquals(CurrentPage, page) && load is null)
        {
            if (page is SettingsViewModel)
            {
                SelectedItem = owner;
                RestoreSelection();
            }
            if (!preserveRelationshipTrail)
            {
                _relationshipTrail.Clear();
                UpdateRelationshipBackLabels();
            }
            return true;
        }
        if (DepartureEditor is { } current)
        {
            _confirmingDeparture = true;
            bool leave;
            try { leave = await current.CanLeaveAsync(_dialogs, "leave this editor"); }
            finally { _confirmingDeparture = false; }
            if (!leave || version != _navigationVersion) return false;
            current.EndSession();
            _locationReturnEditor = null;
            _locationReturnOwner = null;
            if (SelectedItem?.Page == current)
                SelectedItem = PrimaryItems.First(x => x.PageKey == NavigationPageKey.Kits);
            CurrentPage = SelectedItem?.Page;
            RestoreSelection();
        }
        if (version != _navigationVersion) return false;
        if (load is not null)
        {
            _openingEditor = page as EditorViewModelBase;
            bool loaded;
            try { loaded = await load(); }
            catch (OperationCanceledException) { loaded = false; }
            finally { if (version == _navigationVersion) _openingEditor = null; }
            if (!loaded || version != _navigationVersion) return false;
        }
        SelectedItem = owner;
        RestoreSelection();
        CurrentPage = page;
        if (!preserveRelationshipTrail)
        {
            _relationshipTrail.Clear();
            UpdateRelationshipBackLabels();
        }
        if (load is null) OnPageSelected(owner);
        return true;
    }

    private Task<bool> OpenEditorAsync(EditorViewModelBase editor, Func<Task<bool>> load,
        NavigationPageKey ownerKey = NavigationPageKey.Tools)
    {
        var owner = PrimaryItems.Concat(WorkshopItems).First(x => x.PageKey == ownerKey);
        return TransitionAsync(editor, owner, load, preserveRelationshipTrail: true);
    }

    public Task<bool> OpenRelatedConsumableAsync(int consumableId) =>
        OpenRelatedRecordAsync(NavigationPageKey.Consumables, consumableId);

    public Task<bool> OpenRelatedToolAsync(int toolId) =>
        OpenRelatedRecordAsync(NavigationPageKey.Tools, toolId);

    private async Task<bool> OpenRelatedRecordAsync(NavigationPageKey page, int id)
    {
        RelationshipReturnTarget? origin = CurrentPage switch
        {
            ToolsListViewModel when _tools.SelectedToolDetails is { } tool =>
                new(NavigationPageKey.Tools, tool.Id, tool.Name),
            ConsumablesListViewModel when _consumables.SelectedConsumableDetails is { } consumable =>
                new(NavigationPageKey.Consumables, consumable.Id, consumable.Name),
            _ => null
        };
        if (origin is null || origin.Page == page) return false;
        if (!await OpenWorkshopRecordAsync(page, id)) return false;
        _relationshipTrail.Push(origin);
        UpdateRelationshipBackLabels();
        return true;
    }

    private Task<bool> OpenWorkshopRecordAsync(NavigationPageKey page, int id)
    {
        var owner = WorkshopItems.First(item => item.PageKey == page);
        var version = _navigationVersion + 1;
        return TransitionAsync(owner.Page, owner, async () =>
        {
            if (page == NavigationPageKey.Tools)
            {
                await _tools.ReloadAsync();
                if (version != _navigationVersion) return false;
                await _tools.OpenToolDetailsAsync(id);
                return _tools.SelectedToolDetails?.Id == id;
            }
            await _consumables.ReloadAsync();
            if (version != _navigationVersion) return false;
            await _consumables.OpenConsumableDetailsAsync(id);
            return _consumables.SelectedConsumableDetails?.Id == id;
        }, preserveRelationshipTrail: true);
    }

    public async Task<bool> ReturnToRelationshipOriginAsync()
    {
        if (!_relationshipTrail.TryPeek(out var origin)) return false;
        if (!await OpenWorkshopRecordAsync(origin.Page, origin.Id)) return false;
        _relationshipTrail.Pop();
        UpdateRelationshipBackLabels();
        return true;
    }

    private void UpdateRelationshipBackLabels()
    {
        var label = _relationshipTrail.TryPeek(out var origin)
            ? $"Back to {origin.Name} ({(origin.Page == NavigationPageKey.Tools ? "tool" : "consumable")})"
            : null;
        _tools.RelationshipOriginLabel = label;
        _consumables.RelationshipOriginLabel = label;
    }

    private void OnRelationshipBackRequested(object? sender, EventArgs e) =>
        RunNavigationTask(() => ReturnToRelationshipOriginAsync(), "Could not return to relationship origin");

    public async Task<bool> CanCloseAsync()
    {
        if (_confirmingDeparture || DepartureEditor is { IsDecisionPending: true }
            || CurrentPage == _storageLocations && _storageLocations.IsBusy) return false;
        ++_navigationVersion;
        _openingEditor?.EndSession();
        _openingEditor = null;
        if (DepartureEditor is not { } editor) return true;
        if (!await editor.CanLeaveAsync(_dialogs, "close the application")) return false;
        editor.EndSession();
        _locationReturnEditor = null;
        _locationReturnOwner = null;
        return true;
    }

    private EditorViewModelBase? DepartureEditor => CurrentPage as EditorViewModelBase ?? _locationReturnEditor;

    public async Task<bool> OpenStorageLocationsAsync()
    {
        if (CurrentPage == _storageLocations) return true;
        var owner = WorkshopItems.First(item => item.PageKey == NavigationPageKey.StorageLocations);
        if (CurrentPage is not (ToolEditViewModel or ConsumableEditViewModel))
            return await TransitionAsync(_storageLocations, owner, () => _storageLocations.InitializeAsync());

        var editor = (EditorViewModelBase)CurrentPage;
        if (_confirmingDeparture || !editor.IsEditingEnabled || _storageLocations.IsBusy) return false;
        var version = ++_navigationVersion;
        var returnOwner = SelectedItem;
        var selectedId = editor == _toolEditor
            ? _toolEditor.SelectedStorageLocation?.Id : _consumableEditor.SelectedStorageLocation?.Id;
        if (!await _storageLocations.InitializeAsync(true, selectedId)
            || version != _navigationVersion || CurrentPage != editor || !editor.IsEditingEnabled) return false;

        // This reference-data excursion retains the entire session, including its dirty baseline and photo.
        _locationReturnEditor = editor;
        _locationReturnOwner = returnOwner;
        SelectedItem = owner;
        RestoreSelection();
        CurrentPage = _storageLocations;
        return true;
    }

    public async Task<bool> ReturnFromStorageLocationsAsync()
    {
        if (CurrentPage != _storageLocations || _storageLocations.IsBusy || _confirmingDeparture
            || DepartureEditor is { IsDecisionPending: true }) return false;
        if (_locationReturnEditor is not { } editor)
            return await NavigateToPageAsync(NavigationPageKey.Tools);
        var version = ++_navigationVersion;
        var selectedId = _storageLocations.SelectedLocation is { IsActive: true } selected ? selected.Id : (int?)null;
        if (editor == _toolEditor) await _toolEditor.RefreshStorageLocationsAsync(selectedId);
        else await _consumableEditor.RefreshStorageLocationsAsync(selectedId);
        if (version != _navigationVersion || _locationReturnEditor != editor || !editor.IsSessionReady) return false;
        SelectedItem = _locationReturnOwner;
        _locationReturnEditor = null;
        _locationReturnOwner = null;
        RestoreSelection();
        CurrentPage = editor;
        return true;
    }

    private void OnManageStorageLocationsRequested(object? sender, EventArgs e)
    {
        if (sender == CurrentPage)
            RunNavigationTask(() => OpenStorageLocationsAsync(), "Could not open storage locations");
    }

    private void OnStorageLocationsClosed(object? sender, EventArgs e) =>
        RunNavigationTask(() => ReturnFromStorageLocationsAsync(), "Could not return from storage locations");

    private Task RefreshStorageLocationConsumersAsync() => Task.WhenAll(
        _tools.ReloadAsync(), _consumables.ReloadAsync(),
        _toolEditor.RefreshStorageLocationsAsync(), _consumableEditor.RefreshStorageLocationsAsync());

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
                    await OpenWorkshopViewAsync(NavigationPageKey.Tools, () => _tools.ShowActiveToolsAsync());
                    break;
                case WorkshopSummaryNavigationTarget.MaintenanceDue:
                    NavigateTo(NavigationPageKey.MaintenanceDue);
                    break;
                case WorkshopSummaryNavigationTarget.BrokenTools:
                    await OpenWorkshopViewAsync(NavigationPageKey.Tools,
                        () => _tools.ShowStatusAsync(ToolStatus.Broken));
                    break;
                case WorkshopSummaryNavigationTarget.LowStockConsumables:
                    NavigateTo(NavigationPageKey.LowStock);
                    break;
                case WorkshopSummaryNavigationTarget.OutOfStockConsumables:
                    await OpenWorkshopViewAsync(NavigationPageKey.Consumables,
                        () => _consumables.ShowStockStateAsync(ConsumableStockState.OutOfStock));
                    break;
                case WorkshopSummaryNavigationTarget.ExpiredConsumables:
                    await OpenWorkshopViewAsync(NavigationPageKey.Consumables,
                        () => _consumables.ShowExpirationStateAsync(ConsumableExpirationState.Expired));
                    break;
                case WorkshopSummaryNavigationTarget.ExpiringSoonConsumables:
                    await OpenWorkshopViewAsync(NavigationPageKey.Consumables,
                        () => _consumables.ShowExpirationStateAsync(ConsumableExpirationState.ExpiringSoon));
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
            await OpenEditorAsync(_toolEditor, () => _toolEditor.StartNewAsync());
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
            await OpenEditorAsync(_toolEditor, () => _toolEditor.LoadForEditAsync(toolId));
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
            await TransitionAsync(_toolCategories,
                WorkshopItems.First(x => x.PageKey == NavigationPageKey.Tools),
                async () => { await _toolCategories.InitializeAsync(); return true; });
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
            await OpenEditorAsync(_maintenanceEditor, () => _maintenanceEditor.StartNewAsync(toolId));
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
            await OpenEditorAsync(_maintenanceEditor, () => _maintenanceEditor.LoadForEditAsync(recordId));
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
            await OpenEditorAsync(_relationshipEditor,
                () => _relationshipEditor.StartAddForToolAsync(toolId,
                    _tools.SelectedToolDetails?.Name ?? "Selected tool"));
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
        RunNavigationTask(() => OpenEditorAsync(_relationshipEditor,
            () => _relationshipEditor.StartEditAsync(relationship, RelationshipEditorOrigin.Tool)),
            "Could not open relationship editor");
    }

    private async void OnToolConsumableOpenRequested(
        object? sender,
        int consumableId)
    {
        try
        {
            await OpenRelatedConsumableAsync(consumableId);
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
            await OpenEditorAsync(_relationshipEditor,
                () => _relationshipEditor.StartAddForConsumableAsync(consumableId,
                    _consumables.SelectedConsumableDetails?.Name ?? "Selected consumable"),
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
        RunNavigationTask(() => OpenEditorAsync(_relationshipEditor,
            () => _relationshipEditor.StartEditAsync(relationship, RelationshipEditorOrigin.Consumable),
            NavigationPageKey.Consumables), "Could not open relationship editor");
    }

    private async void OnConsumableToolOpenRequested(
        object? sender,
        int toolId)
    {
        try
        {
            await OpenRelatedToolAsync(toolId);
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
                await OpenWorkshopRecordAsync(NavigationPageKey.Tools, e.ToolId);
            }
            else
            {
                await OpenWorkshopRecordAsync(NavigationPageKey.Consumables, e.ConsumableId);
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
                if (e.ToolId > 0)
                {
                    await OpenWorkshopRecordAsync(NavigationPageKey.Tools, e.ToolId);
                }
            }
            else
            {
                if (e.ConsumableId > 0)
                {
                    await OpenWorkshopRecordAsync(NavigationPageKey.Consumables, e.ConsumableId);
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
            await NavigateToPageAsync(NavigationPageKey.Tools);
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
            if (await NavigateToPageAsync(NavigationPageKey.Tools))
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
            if (await NavigateToPageAsync(NavigationPageKey.Tools))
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
            if (await NavigateToPageAsync(NavigationPageKey.Tools))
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
            await OpenEditorAsync(_consumableEditor, () => _consumableEditor.StartNewAsync(),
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
            await OpenEditorAsync(_consumableEditor, () => _consumableEditor.LoadForEditAsync(consumableId),
                NavigationPageKey.Consumables);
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
            await TransitionAsync(_consumableCategories,
                WorkshopItems.First(x => x.PageKey == NavigationPageKey.Consumables),
                async () => { await _consumableCategories.InitializeAsync(); return true; });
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
            await NavigateToPageAsync(NavigationPageKey.Tools);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not reload tools", ex);
        }
    }

    private async void OnNewKitRequested(object? sender, EventArgs e)
    {
        try
        {
            await OpenKitAsync();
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
            await OpenKitAsync(kitId);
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
            await NavigateToPageAsync(NavigationPageKey.Kits);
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
            // Attempt every refresh even if one fails. This event also covers
            // lookup-only changes and partial/canceled imports.
            await Task.WhenAll(
                _kits.ReloadAsync(),
                _summary.InitializeAsync(),
                _lookups.RefreshCommand.ExecuteAsync(null),
                _tools.ReloadAsync(),
                _consumables.ReloadAsync());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await ShowNavigationErrorAsync("Could not refresh screens after import", ex);
        }
    }

    private Task RefreshLookupConsumersAsync(LookupType type)
    {
        var refreshes = new List<Task>
        {
            _kits.ReloadAsync(),
            _summary.InitializeAsync(),
            _addKit.RefreshLookupsAsync()
        };
        if (type is LookupType.Manufacturer or LookupType.Seller)
        {
            refreshes.Add(_tools.ReloadAsync());
            refreshes.Add(_consumables.ReloadAsync());
            refreshes.Add(_toolEditor.RefreshLookupsAsync());
            refreshes.Add(_consumableEditor.RefreshLookupsAsync());
        }
        return Task.WhenAll(refreshes);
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
