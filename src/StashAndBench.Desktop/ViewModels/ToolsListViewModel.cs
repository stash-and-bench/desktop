using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;
using StashAndBench.Domain.Enums;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class ToolsListViewModel : PageViewModelBase
{
    private readonly IWorkshopService _workshop;
    private readonly IKitLookupService _kitLookups;
    private readonly IWorkshopLookupService _workshopLookups;
    private readonly IUserDialogService _dialogs;
    private readonly IExternalLinkService _externalLinks;
    private readonly CurrencyOptions _currencyOptions;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;
    private readonly TimeProvider _timeProvider;
    private CancellationTokenSource? _refreshDebounce;
    private bool _isInitialized;
    private bool _suppressRefresh;
    private bool _suppressSelectedToolDetailsLoad;
    private int? _externalToolId;
    private int _detailsLoadVersion;
    private long _lookupLoadVersion;
    private long _refreshVersion;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string? searchText;

    [ObservableProperty]
    private WorkshopLookupValueDto? selectedCategoryFilter;

    [ObservableProperty]
    private LookupItemDto? selectedManufacturerFilter;

    [ObservableProperty]
    private ToolStatusOption? selectedStatusFilter;

    [ObservableProperty]
    private ToolConditionOption? selectedConditionFilter;

    [ObservableProperty]
    private WorkshopLookupValueDto? selectedStorageLocationFilter;

    [ObservableProperty]
    private bool favoritesOnly;

    [ObservableProperty]
    private bool activeOnly;

    [ObservableProperty]
    private ToolSortOption? selectedSortOption;

    [ObservableProperty]
    private bool sortDescending;

    [ObservableProperty]
    private ToolListItemViewModel? selectedTool;

    [ObservableProperty]
    private ToolDetailsSummaryViewModel? selectedToolDetails;

    [ObservableProperty]
    private string maintenanceCostSummaryText = "No recorded maintenance costs.";

    [ObservableProperty]
    private string statusText = "Ready";

    public ToolsListViewModel(
        IWorkshopService workshop,
        IKitLookupService kitLookups,
        IWorkshopLookupService workshopLookups,
        IUserDialogService dialogs,
        IExternalLinkService externalLinks,
        CurrencyOptions options,
        ILocalCurrencySettingsService localCurrencySettings,
        TimeProvider timeProvider)
        : base("Tools", "Workshop inventory")
    {
        _workshop = workshop;
        _kitLookups = kitLookups;
        _workshopLookups = workshopLookups;
        _dialogs = dialogs;
        _externalLinks = externalLinks;
        _currencyOptions = options;
        _localCurrencySettings = localCurrencySettings;
        _timeProvider = timeProvider;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
        _localCurrencySettings.LocalCurrencyChanged += OnLocalCurrencyChanged;

        foreach (var status in Enum.GetValues<ToolStatus>())
        {
            Statuses.Add(new ToolStatusOption(status.ToDisplayName(), status));
        }

        foreach (var condition in Enum.GetValues<ToolCondition>())
        {
            Conditions.Add(new ToolConditionOption(condition.ToDisplayName(), condition));
        }

        SortOptions.Add(new ToolSortOption("Name", ToolSortField.Name));
        SortOptions.Add(new ToolSortOption("Category", ToolSortField.Category));
        SortOptions.Add(new ToolSortOption("Manufacturer", ToolSortField.Manufacturer));
        SortOptions.Add(new ToolSortOption("Purchase date", ToolSortField.PurchaseDate));
        SortOptions.Add(new ToolSortOption("Status", ToolSortField.Status));
        SortOptions.Add(new ToolSortOption("Condition", ToolSortField.Condition));
        SortOptions.Add(new ToolSortOption("Next maintenance", ToolSortField.NextMaintenanceDate));
        SelectedSortOption = SortOptions[0];
    }

    [ObservableProperty]
    private bool isDetailsOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRelationshipOrigin))]
    private string? relationshipOriginLabel;

    public bool HasRelationshipOrigin => RelationshipOriginLabel is not null;

    public event EventHandler? RelationshipBackRequested;

    [RelayCommand]
    private void BackToRelationshipOrigin() => RelationshipBackRequested?.Invoke(this, EventArgs.Empty);

    public event EventHandler? NewToolRequested;

    public event EventHandler<int>? EditToolRequested;

    public event EventHandler? ManageCategoriesRequested;

    public event EventHandler<int>? AddMaintenanceRequested;

    public event EventHandler<int>? EditMaintenanceRequested;

    public event EventHandler<int>? AddConsumableRelationshipRequested;

    public event EventHandler<ToolConsumableRelationshipDto>?
        EditConsumableRelationshipRequested;

    public event EventHandler<int>? OpenConsumableRequested;

    public event EventHandler? ExternalToolDetailsOpened;

    public ObservableCollection<ToolListItemViewModel> Tools { get; private set; } = new();

    public ObservableCollection<ToolMaintenanceRecordViewModel> MaintenanceHistory { get; } =
        new();

    public ObservableCollection<ToolConsumableRelationshipViewModel>
        RequiredConsumables
    { get; } = new();

    public ObservableCollection<ToolConsumableRelationshipViewModel>
        ReplacementPartConsumables
    { get; } = new();

    public ObservableCollection<ToolConsumableRelationshipViewModel>
        RecommendedConsumables
    { get; } = new();

    public ObservableCollection<ToolConsumableRelationshipViewModel>
        CompatibleConsumables
    { get; } = new();

    public ObservableCollection<WorkshopLookupValueDto> Categories { get; } = new();

    public ObservableCollection<LookupItemDto> Manufacturers { get; } = new();

    public ObservableCollection<ToolStatusOption> Statuses { get; } = new();

    public ObservableCollection<ToolConditionOption> Conditions { get; } = new();

    public ObservableCollection<WorkshopLookupValueDto> StorageLocations { get; } = new();

    public ObservableCollection<ToolSortOption> SortOptions { get; } = new();

    public string SummaryText => $"{Tools.Count} tools shown";

    public string FilterSummaryText => HasActiveFilters ? "Filtered inventory" : "All tools";

    public bool HasTools => Tools.Count > 0;

    public bool HasNoTools => Tools.Count == 0 && !IsBusy;

    public bool OutsideFilters => _externalToolId.HasValue && HasSelectedToolDetails;

    // The All view owns its rows, but uses the same focused reads and mutation commands.
    internal Func<CancellationToken, Task>? RefreshInventory { get; set; }

    internal Task ShowInventoryDetailsAsync(int? id, CancellationToken token)
    {
        _refreshDebounce?.Cancel();
        ++_refreshVersion;
        ++_lookupLoadVersion;
        _suppressSelectedToolDetailsLoad = true;
        try { SelectedTool = null; }
        finally { _suppressSelectedToolDetailsLoad = false; }
        _externalToolId = null;
        if (SelectedToolDetails?.Id != id || id is null)
        {
            ++_detailsLoadVersion;
            SelectedToolDetails = null;
            ReplaceMaintenanceHistory([]);
            ReplaceConsumableRelationships([]);
        }
        IsBusy = false;
        return id is int key ? LoadDetailsCoreAsync(key, "tool", false, token) : Task.CompletedTask;
    }

    internal void ApplySharedFilters(string? text, LookupItemDto? maker, WorkshopLookupValueDto? location)
    {
        _suppressRefresh = true;
        try
        {
            SearchText = text;
            SelectedManufacturerFilter = maker;
            SelectedStorageLocationFilter = location;
        }
        finally { _suppressRefresh = false; }
    }

    public bool HasSelectedToolDetails => SelectedToolDetails is not null;

    public bool HasNoSelectedToolDetails => SelectedToolDetails is null;

    public bool HasMaintenanceHistory => MaintenanceHistory.Count > 0;

    public bool HasNoMaintenanceHistory => MaintenanceHistory.Count == 0;

    public bool HasRequiredConsumables => RequiredConsumables.Count > 0;

    public bool HasReplacementPartConsumables =>
        ReplacementPartConsumables.Count > 0;

    public bool HasRecommendedConsumables => RecommendedConsumables.Count > 0;

    public bool HasCompatibleConsumables => CompatibleConsumables.Count > 0;

    public bool HasAnyConsumableRelationships =>
        HasRequiredConsumables
        || HasReplacementPartConsumables
        || HasRecommendedConsumables
        || HasCompatibleConsumables;

    public bool HasNoConsumableRelationships => !HasAnyConsumableRelationships;

    public bool HasRequiredStockShortages => RequiredConsumables.Any(item =>
        item.Relationship.StockState is ConsumableStockState.OutOfStock or ConsumableStockState.LowStock);

    public string RequiredStockSummaryText
    {
        get
        {
            if (!HasRequiredConsumables) return "No required consumables linked.";
            var outOfStock = RequiredConsumables.Count(item =>
                item.Relationship.StockState == ConsumableStockState.OutOfStock);
            var lowStock = RequiredConsumables.Count(item =>
                item.Relationship.StockState == ConsumableStockState.LowStock);
            var unknown = RequiredConsumables.Count(item =>
                item.Relationship.StockState is ConsumableStockState.Unknown or ConsumableStockState.NotTracked);
            var summary = new List<string>();
            if (outOfStock > 0) summary.Add($"{outOfStock} out of stock");
            if (lowStock > 0) summary.Add($"{lowStock} low stock");
            if (unknown > 0) summary.Add($"{unknown} unknown or not tracked");
            return summary.Count > 0
                ? string.Join(" · ", summary)
                : "All required consumables are in stock.";
        }
    }

    private bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(SearchText)
        || SelectedCategoryFilter is not null
        || SelectedManufacturerFilter is not null
        || SelectedStatusFilter is not null
        || SelectedConditionFilter is not null
        || SelectedStorageLocationFilter is not null
        || FavoritesOnly
        || ActiveOnly;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
        {
            return;
        }

        IsBusy = true;
        StatusText = "Loading tools";

        try
        {
            if (!await LoadLookupsAsync(cancellationToken)) return;
            _isInitialized = true;
            await RefreshCoreAsync(cancellationToken);
        }
        finally
        {
            IsBusy = false;
            OnSummaryChanged();
        }
    }

    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        ++_refreshVersion;
        ++_detailsLoadVersion;
        _refreshDebounce?.Cancel();
        if (!_isInitialized)
        {
            await InitializeAsync(cancellationToken);
            return;
        }

        if (!await LoadLookupsAsync(cancellationToken)) return;
        await RefreshCoreAsync(cancellationToken);
    }

    public Task ShowActiveToolsAsync(
        CancellationToken cancellationToken = default)
    {
        _suppressRefresh = true;
        try
        {
            ResetFilters();
            ActiveOnly = true;
        }
        finally
        {
            _suppressRefresh = false;
        }

        return LoadPresetAsync(cancellationToken);
    }

    public Task ShowStatusAsync(
        ToolStatus status,
        CancellationToken cancellationToken = default)
    {
        _suppressRefresh = true;
        try
        {
            ResetFilters();
            SelectedStatusFilter = Statuses.First(option =>
                option.Status == status);
        }
        finally
        {
            _suppressRefresh = false;
        }

        return LoadPresetAsync(cancellationToken);
    }

    public async Task OpenToolDetailsAsync(
        int toolId,
        CancellationToken cancellationToken = default)
    {
        if (!_isInitialized)
        {
            await InitializeAsync(cancellationToken);
        }

        var existing = Tools.FirstOrDefault(tool => tool.Id == toolId);
        _externalToolId = existing is null ? toolId : null;
        _suppressSelectedToolDetailsLoad = true;
        try
        {
            SelectedTool = existing;
        }
        finally
        {
            _suppressSelectedToolDetailsLoad = false;
        }

        await LoadDetailsCoreAsync(
            toolId,
            existing?.Name ?? "tool",
            requireSelectedTool: false,
            cancellationToken);
        if (SelectedToolDetails?.Id == toolId && !cancellationToken.IsCancellationRequested)
        {
            IsDetailsOpen = true;
            ExternalToolDetailsOpened?.Invoke(this, EventArgs.Empty);
        }
    }

    [RelayCommand]
    private Task RefreshAsync(CancellationToken cancellationToken) => ReloadAsync(cancellationToken);

    [RelayCommand]
    private void NewTool()
    {
        NewToolRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ManageCategories()
    {
        ManageCategoriesRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void AddMaintenance()
    {
        if (SelectedToolDetails is not null)
        {
            AddMaintenanceRequested?.Invoke(this, SelectedToolDetails.Id);
        }
    }

    [RelayCommand]
    private void EditMaintenance(ToolMaintenanceRecordViewModel? record)
    {
        if (record is not null)
        {
            EditMaintenanceRequested?.Invoke(this, record.Id);
        }
    }

    [RelayCommand]
    private void AddConsumableRelationship()
    {
        if (SelectedToolDetails is not null)
        {
            AddConsumableRelationshipRequested?.Invoke(
                this,
                SelectedToolDetails.Id);
        }
    }

    [RelayCommand]
    private void EditConsumableRelationship(
        ToolConsumableRelationshipViewModel? relationship)
    {
        if (relationship is not null)
        {
            EditConsumableRelationshipRequested?.Invoke(
                this,
                relationship.Relationship);
        }
    }

    [RelayCommand]
    private void OpenConsumable(
        ToolConsumableRelationshipViewModel? relationship)
    {
        if (relationship is not null)
        {
            OpenConsumableRequested?.Invoke(this, relationship.ConsumableId);
        }
    }

    [RelayCommand]
    private async Task RemoveConsumableRelationshipAsync(
        ToolConsumableRelationshipViewModel? relationship,
        CancellationToken cancellationToken)
    {
        if (relationship is null)
        {
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "Remove relationship",
            $"Remove the {relationship.RelationshipType.ToLowerInvariant()} "
                + $"relationship to \"{relationship.ConsumableName}\"? "
                + "Neither the tool nor consumable will be deleted.",
            "Remove");
        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        StatusText = "Removing relationship";
        try
        {
            if (!await _workshop.DeleteToolConsumableAsync(
                    relationship.ToolId,
                    relationship.ConsumableId,
                    relationship.RelationshipTypeValue,
                    cancellationToken))
            {
                await _dialogs.ShowErrorAsync(
                    "Could not remove relationship",
                    "The selected relationship no longer exists.");
                return;
            }

            await (RefreshInventory?.Invoke(cancellationToken) ?? RefreshCoreAsync(cancellationToken));
            StatusText = "Relationship removed";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Could not remove relationship";
            await _dialogs.ShowErrorAsync(
                "Could not remove relationship",
                "The relationship could not be removed. Neither item was changed.",
                ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteMaintenanceAsync(
        ToolMaintenanceRecordViewModel? record,
        CancellationToken cancellationToken)
    {
        if (record is null)
        {
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "Delete maintenance record",
            $"Delete the {record.MaintenanceDateText} maintenance record for "
                + $"\"{record.ToolName}\"? This cannot be undone.",
            "Delete");
        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        StatusText = "Deleting maintenance record";

        try
        {
            if (!await _workshop.DeleteMaintenanceRecordAsync(
                    record.Id,
                    cancellationToken))
            {
                await _dialogs.ShowErrorAsync(
                    "Could not delete maintenance record",
                    "The selected maintenance record no longer exists.");
                return;
            }

            await (RefreshInventory?.Invoke(cancellationToken) ?? RefreshCoreAsync(cancellationToken));
            StatusText = "Maintenance record deleted";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Failed to delete maintenance record";
            await _dialogs.ShowErrorAsync(
                "Could not delete maintenance record",
                "The maintenance record could not be deleted.",
                ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Edit(ToolListItemViewModel? tool)
    {
        if (tool is not null)
        {
            EditToolRequested?.Invoke(this, tool.Id);
        }
    }

    [RelayCommand]
    private async Task ViewDetailsAsync(
        ToolListItemViewModel? tool,
        CancellationToken cancellationToken)
    {
        if (tool is null)
        {
            return;
        }

        await SelectAndLoadDetailsAsync(tool, cancellationToken);
        if (SelectedToolDetails?.Id == tool.Id) IsDetailsOpen = true;
    }

    [RelayCommand]
    private async Task DeleteAsync(
        ToolListItemViewModel? tool,
        CancellationToken cancellationToken)
    {
        if (tool is null)
        {
            return;
        }

        int relatedConsumableCount;
        try
        {
            relatedConsumableCount =
                await _workshop.CountRelatedConsumablesForToolAsync(
                    tool.Id,
                    cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _dialogs.ShowErrorAsync(
                "Could not inspect tool relationships",
                "Linked consumables could not be checked. The tool was not deleted.",
                ex);
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "Delete tool",
            WorkshopRelationshipDeletionMessages.ForTool(
                tool.Name,
                relatedConsumableCount),
            "Delete");
        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        StatusText = $"Deleting {tool.Name}";

        try
        {
            if (!await _workshop.DeleteToolAsync(tool.Id, cancellationToken))
            {
                StatusText = "Tool was not found";
                await _dialogs.ShowErrorAsync(
                    "Could not delete tool",
                    "The selected tool no longer exists.");
                return;
            }

            if (_externalToolId == tool.Id) _externalToolId = null;
            await (RefreshInventory?.Invoke(cancellationToken) ?? RefreshCoreAsync(cancellationToken));
            StatusText = "Tool deleted";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Failed to delete tool";
            await _dialogs.ShowErrorAsync(
                "Could not delete tool",
                "The tool could not be deleted.",
                ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task OpenProductUrlAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedToolDetails?.ProductUrl))
        {
            return;
        }

        var opened = await _externalLinks.OpenAsync(SelectedToolDetails.ProductUrl);
        if (!opened)
        {
            StatusText = "Could not open product URL";
            await _dialogs.ShowErrorAsync(
                "Could not open link",
                "The product URL is missing or is not a valid HTTP/HTTPS URL.");
            return;
        }

        StatusText = "Product URL opened";
    }

    [RelayCommand]
    private void ClearFilters()
    {
        _suppressRefresh = true;
        ResetFilters();
        _suppressRefresh = false;
        RequestRefresh();
    }

    [RelayCommand]
    private void ClearActiveToolsFilter() => ActiveOnly = false;

    private void ResetFilters()
    {
        SearchText = null;
        SelectedCategoryFilter = null;
        SelectedManufacturerFilter = null;
        SelectedStatusFilter = null;
        SelectedConditionFilter = null;
        SelectedStorageLocationFilter = null;
        FavoritesOnly = false;
        SortDescending = false;
        SelectedSortOption = SortOptions.FirstOrDefault();
        ActiveOnly = false;
    }

    private Task LoadPresetAsync(CancellationToken cancellationToken)
    {
        _refreshDebounce?.Cancel();
        return _isInitialized
            ? RefreshCoreAsync(cancellationToken)
            : InitializeAsync(cancellationToken);
    }

    private async Task SelectAndLoadDetailsAsync(
        ToolListItemViewModel tool,
        CancellationToken cancellationToken)
    {
        if (!ReferenceEquals(SelectedTool, tool))
        {
            _suppressSelectedToolDetailsLoad = true;

            try
            {
                SelectedTool = tool;
            }
            finally
            {
                _suppressSelectedToolDetailsLoad = false;
            }
        }

        await LoadDetailsAsync(tool, cancellationToken);
    }

    private async Task LoadDetailsAsync(
        ToolListItemViewModel tool,
        CancellationToken cancellationToken)
    {
        await LoadDetailsCoreAsync(
            tool.Id,
            tool.Name,
            requireSelectedTool: true,
            cancellationToken);
    }

    private async Task LoadDetailsCoreAsync(
        int toolId,
        string toolName,
        bool requireSelectedTool,
        CancellationToken cancellationToken)
    {
        var loadVersion = ++_detailsLoadVersion;
        IsBusy = true;
        StatusText = $"Loading {toolName}";

        try
        {
            var detailsTask = _workshop.GetToolDetailsAsync(toolId, cancellationToken);
            var historyTask = _workshop.ListMaintenanceHistoryAsync(
                toolId,
                cancellationToken);
            var relationshipsTask =
                _workshop.ListToolConsumableRelationshipsForToolAsync(
                    toolId,
                    cancellationToken);
            await Task.WhenAll(detailsTask, historyTask, relationshipsTask);

            var details = await detailsTask;
            var history = await historyTask;
            var relationships = await relationshipsTask;
            if (loadVersion != _detailsLoadVersion || cancellationToken.IsCancellationRequested
                || (requireSelectedTool && SelectedTool?.Id != toolId))
            {
                return;
            }

            if (details is null)
            {
                SelectedToolDetails = null;
                ReplaceMaintenanceHistory([]);
                ReplaceConsumableRelationships([]);
                StatusText = "Tool was not found";
                await _dialogs.ShowErrorAsync(
                    "Tool not found",
                    "The selected tool no longer exists.");
                return;
            }

            SelectedToolDetails = new ToolDetailsSummaryViewModel(details, _currencyOptions);
            ReplaceMaintenanceHistory(history);
            ReplaceConsumableRelationships(relationships);
            StatusText = "Ready";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (loadVersion != _detailsLoadVersion || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            StatusText = "Failed to load tool details";
            await _dialogs.ShowErrorAsync(
                "Failed to load tool",
                "The selected tool details could not be loaded.",
                ex);
        }
        finally
        {
            if (loadVersion == _detailsLoadVersion)
            {
                IsBusy = false;
            }
        }
    }

    private void ReplaceMaintenanceHistory(
        IReadOnlyList<ToolMaintenanceRecordDto> records)
    {
        MaintenanceHistory.Clear();
        var activeId = records.OrderByDescending(record => record.MaintenanceDate)
            .ThenByDescending(record => record.Id).FirstOrDefault()?.Id;
        foreach (var record in records)
        {
            MaintenanceHistory.Add(new ToolMaintenanceRecordViewModel(record, record.Id == activeId));
        }

        MaintenanceCostSummaryText =
            ToolMaintenanceRecordViewModel.FormatTotalRecordedCost(records);
        OnPropertyChanged(nameof(HasMaintenanceHistory));
        OnPropertyChanged(nameof(HasNoMaintenanceHistory));
    }

    private void ReplaceConsumableRelationships(
        IReadOnlyList<ToolConsumableRelationshipDto> relationships)
    {
        RequiredConsumables.Clear();
        ReplacementPartConsumables.Clear();
        RecommendedConsumables.Clear();
        CompatibleConsumables.Clear();

        foreach (var relationship in relationships)
        {
            var item = new ToolConsumableRelationshipViewModel(relationship);
            GetRelationshipCollection(relationship.RelationshipType).Add(item);
        }

        OnPropertyChanged(nameof(HasRequiredConsumables));
        OnPropertyChanged(nameof(HasReplacementPartConsumables));
        OnPropertyChanged(nameof(HasRecommendedConsumables));
        OnPropertyChanged(nameof(HasCompatibleConsumables));
        OnPropertyChanged(nameof(HasAnyConsumableRelationships));
        OnPropertyChanged(nameof(HasNoConsumableRelationships));
        OnPropertyChanged(nameof(HasRequiredStockShortages));
        OnPropertyChanged(nameof(RequiredStockSummaryText));
    }

    private ObservableCollection<ToolConsumableRelationshipViewModel>
        GetRelationshipCollection(
            ToolConsumableRelationshipType relationshipType)
    {
        return relationshipType switch
        {
            ToolConsumableRelationshipType.Required => RequiredConsumables,
            ToolConsumableRelationshipType.ReplacementPart =>
                ReplacementPartConsumables,
            ToolConsumableRelationshipType.Recommended =>
                RecommendedConsumables,
            _ => CompatibleConsumables
        };
    }

    private async Task<bool> LoadLookupsAsync(CancellationToken cancellationToken)
    {
        var version = ++_lookupLoadVersion;
        var categories = await _workshopLookups.ListAsync(WorkshopLookupType.ToolCategory, activeOnly: false, cancellationToken);
        var manufacturers = await _kitLookups.ListManufacturersAsync(false, cancellationToken);
        var locations = await _workshopLookups.ListAsync(WorkshopLookupType.StorageLocation, activeOnly: false, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (version != _lookupLoadVersion) return false;
        var categoryId = SelectedCategoryFilter?.Id;
        var storageLocationId = SelectedStorageLocationFilter?.Id;

        _suppressRefresh = true;

        try
        {
            Categories.Clear();
            foreach (var value in categories) Categories.Add(value);
            SelectedManufacturerFilter = LookupChoices.Replace(Manufacturers, manufacturers, SelectedManufacturerFilter, false);
            StorageLocations.Clear();
            foreach (var value in locations) StorageLocations.Add(value);

            SelectedCategoryFilter = FindById(Categories, categoryId);
            SelectedStorageLocationFilter = FindById(StorageLocations, storageLocationId);
        }
        finally
        {
            _suppressRefresh = false;
        }
        return true;
    }

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        var version = ++_refreshVersion;
        ++_detailsLoadVersion;
        IsBusy = true;
        StatusText = "Loading tools";

        try
        {
            var tools = await _workshop.ListToolItemsAsync(
                new ToolListQuery
                {
                    SearchText = SearchText,
                    CategoryId = SelectedCategoryFilter?.Id,
                    ManufacturerId = SelectedManufacturerFilter?.Id,
                    Status = SelectedStatusFilter?.Status,
                    Condition = SelectedConditionFilter?.Condition,
                    StorageLocationId = SelectedStorageLocationFilter?.Id,
                    FavoritesOnly = FavoritesOnly,
                    ActiveOnly = ActiveOnly,
                    SortBy = SelectedSortOption?.Field ?? ToolSortField.Name,
                    SortDirection = SortDescending
                        ? SortDirection.Descending
                        : SortDirection.Ascending
                },
                cancellationToken);

            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            // Capture selection at publication time, and ignore grid selection callbacks
            // while replacing rows. A refresh must not reopen an earlier selection.
            var selectedId = SelectedTool?.Id ?? _externalToolId;
            _suppressSelectedToolDetailsLoad = true;
            try
            {
                Tools = new ObservableCollection<ToolListItemViewModel>(
                    tools.Select(tool => new ToolListItemViewModel(tool)));
                OnPropertyChanged(nameof(Tools));
                SelectedTool = Tools.FirstOrDefault(tool => tool.Id == selectedId);
            }
            finally
            {
                _suppressSelectedToolDetailsLoad = false;
            }

            if (SelectedTool is { } selected)
            {
                _externalToolId = null;
                await LoadDetailsAsync(selected, cancellationToken);
            }
            else if (_externalToolId is { } externalId)
            {
                await LoadDetailsCoreAsync(externalId, "tool", false, cancellationToken);
            }
            else
            {
                ++_detailsLoadVersion;
                SelectedToolDetails = null;
                ReplaceMaintenanceHistory([]);
                ReplaceConsumableRelationships([]);
            }
            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            StatusText = "Ready";
            OnSummaryChanged();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            StatusText = "Failed to load tools";
            await _dialogs.ShowErrorAsync(
                "Failed to load tools",
                "The tools inventory could not be loaded.",
                ex);
        }
        finally
        {
            if (version == _refreshVersion)
            {
                IsBusy = false;
                OnSummaryChanged();
            }
        }
    }

    private void RequestRefresh()
    {
        if (!_isInitialized || _suppressRefresh)
        {
            OnSummaryChanged();
            return;
        }

        ++_refreshVersion;
        ++_detailsLoadVersion;
        _refreshDebounce?.Cancel();
        _refreshDebounce = new CancellationTokenSource();
        _ = RefreshAfterDelayAsync(_refreshDebounce.Token);
    }

    private async Task RefreshAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), _timeProvider, cancellationToken);
            await RefreshCoreAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void OnSummaryChanged()
    {
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(FilterSummaryText));
        OnPropertyChanged(nameof(HasTools));
        OnPropertyChanged(nameof(HasNoTools));
        OnPropertyChanged(nameof(HasSelectedToolDetails));
        OnPropertyChanged(nameof(HasNoSelectedToolDetails));
    }

    partial void OnSearchTextChanged(string? value) => RequestRefresh();

    partial void OnSelectedCategoryFilterChanged(WorkshopLookupValueDto? value) =>
        RequestRefresh();

    partial void OnSelectedManufacturerFilterChanged(LookupItemDto? value) =>
        RequestRefresh();

    partial void OnSelectedStatusFilterChanged(ToolStatusOption? value) =>
        RequestRefresh();

    partial void OnSelectedConditionFilterChanged(ToolConditionOption? value) =>
        RequestRefresh();

    partial void OnSelectedStorageLocationFilterChanged(WorkshopLookupValueDto? value) =>
        RequestRefresh();

    partial void OnFavoritesOnlyChanged(bool value) => RequestRefresh();

    partial void OnActiveOnlyChanged(bool value) => RequestRefresh();

    partial void OnSelectedSortOptionChanged(ToolSortOption? value) => RequestRefresh();

    partial void OnSortDescendingChanged(bool value) => RequestRefresh();

    partial void OnSelectedToolChanged(ToolListItemViewModel? value)
    {
        if (_suppressSelectedToolDetailsLoad)
        {
            return;
        }

        _externalToolId = null;

        if (value is null)
        {
            _detailsLoadVersion++;
            SelectedToolDetails = null;
            ReplaceMaintenanceHistory([]);
            ReplaceConsumableRelationships([]);
            StatusText = "Ready";
            IsBusy = false;
            return;
        }

        _ = LoadDetailsAsync(value, CancellationToken.None);
    }

    partial void OnSelectedToolDetailsChanged(ToolDetailsSummaryViewModel? value)
    {
        OnPropertyChanged(nameof(OutsideFilters));
        if (value is null) IsDetailsOpen = false;
        OnSummaryChanged();
    }

    partial void OnIsBusyChanged(bool value) => OnSummaryChanged();

    private void OnLocalCurrencyChanged(object? sender, LocalCurrencyChangedEventArgs e)
    {
        SelectedToolDetails?.NotifyLocalCurrencyChanged();
    }

    private static T? FindById<T>(IEnumerable<T> values, int? id)
        where T : class
    {
        if (!id.HasValue)
        {
            return null;
        }

        return values.FirstOrDefault(value => value switch
        {
            LookupItemDto lookup => lookup.Id == id.Value,
            WorkshopLookupValueDto lookup => lookup.Id == id.Value,
            _ => false
        });
    }
}

public sealed record ToolStatusOption(string DisplayName, ToolStatus Status);

public sealed record ToolConditionOption(string DisplayName, ToolCondition Condition);

public sealed record ToolSortOption(string DisplayName, ToolSortField Field);
