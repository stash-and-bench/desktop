using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StashAndBench.Application.ConsumablePhotos;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;
using StashAndBench.Domain.Entities;
using StashAndBench.Domain.Enums;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class ConsumablesListViewModel
    : PageViewModelBase,
      IDisposable
{
    private readonly IWorkshopService _workshop;
    private readonly IKitLookupService _kitLookups;
    private readonly IWorkshopLookupService _workshopLookups;
    private readonly IUserDialogService _dialogs;
    private readonly IExternalLinkService _externalLinks;
    private readonly CurrencyOptions _currencyOptions;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;
    private readonly TimeProvider _timeProvider;
    private readonly IConsumablePhotoService? _photoService;
    private readonly IConsumablePhotoBitmapService? _photoBitmaps;
    private readonly IConsumablePhotoPreviewService? _photoPreviewService;
    private readonly IConsumableThumbnailCache? _thumbnailCache;
    private readonly ILogger<ConsumablesListViewModel> _logger;
    private CancellationTokenSource? _refreshDebounce;
    private bool _isInitialized;
    private bool _suppressRefresh;
    private bool _suppressSelectedDetailsLoad;
    private int _detailsLoadVersion;
    private long _photoLoadVersion;
    private long _lookupLoadVersion;
    private long _refreshVersion;
    private byte[]? _selectedPhotoContent;
    private int? _externalConsumableId;
    private bool _isLoadingDetails;

    [ObservableProperty]
    private bool isMutating;

    [ObservableProperty]
    private ObservableCollection<ConsumableListItemViewModel> consumables = new();

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string? searchText;

    [ObservableProperty]
    private WorkshopLookupValueDto? selectedCategoryFilter;

    [ObservableProperty]
    private LookupItemDto? selectedManufacturerFilter;

    [ObservableProperty]
    private ConsumableTrackingModeOption? selectedTrackingModeFilter;

    [ObservableProperty]
    private ConsumableStockStateOption? selectedStockStateFilter;

    [ObservableProperty]
    private bool needsRestockOnly;

    [ObservableProperty]
    private WorkshopLookupValueDto? selectedStorageLocationFilter;

    [ObservableProperty]
    private ConsumableExpirationStateOption? selectedExpirationStateFilter;

    [ObservableProperty]
    private ConsumableSortOption? selectedSortOption;

    [ObservableProperty]
    private bool sortDescending;

    [ObservableProperty]
    private ConsumableListItemViewModel? selectedConsumable;

    [ObservableProperty]
    private ConsumableDetailsSummaryViewModel? selectedConsumableDetails;

    [ObservableProperty]
    private string? setQuantityText;

    [ObservableProperty]
    private ConsumableApproximateLevelOption? selectedQuickApproximateLevel;

    [ObservableProperty]
    private string statusText = "Ready";

    public ConsumablesListViewModel(
        IWorkshopService workshop,
        IKitLookupService kitLookups,
        IWorkshopLookupService workshopLookups,
        IUserDialogService dialogs,
        IExternalLinkService externalLinks,
        CurrencyOptions options,
        ILocalCurrencySettingsService localCurrencySettings,
        TimeProvider timeProvider,
        IConsumablePhotoService? photoService = null,
        IConsumablePhotoBitmapService? photoBitmaps = null,
        IConsumablePhotoPreviewService? photoPreviewService = null,
        IConsumableThumbnailCache? thumbnailCache = null,
        ILogger<ConsumablesListViewModel>? logger = null)
        : base("Consumables", "Workshop stock inventory")
    {
        _workshop = workshop;
        _kitLookups = kitLookups;
        _workshopLookups = workshopLookups;
        _dialogs = dialogs;
        _externalLinks = externalLinks;
        _currencyOptions = options;
        _localCurrencySettings = localCurrencySettings;
        _timeProvider = timeProvider;
        _photoService = photoService;
        _photoBitmaps = photoBitmaps;
        _photoPreviewService = photoPreviewService;
        _thumbnailCache = thumbnailCache;
        _logger = logger ?? NullLogger<ConsumablesListViewModel>.Instance;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
        _localCurrencySettings.LocalCurrencyChanged += OnLocalCurrencyChanged;

        foreach (var mode in Enum.GetValues<ConsumableTrackingMode>())
        {
            TrackingModes.Add(
                new ConsumableTrackingModeOption(mode.ToDisplayName(), mode));
        }

        foreach (var state in Enum.GetValues<ConsumableStockState>())
        {
            StockStates.Add(
                new ConsumableStockStateOption(state.ToDisplayName(), state));
        }

        foreach (var state in Enum.GetValues<ConsumableExpirationState>())
        {
            ExpirationStates.Add(
                new ConsumableExpirationStateOption(state.ToDisplayName(), state));
        }

        foreach (var level in Enum.GetValues<ConsumableApproximateLevel>())
        {
            ApproximateLevels.Add(
                new ConsumableApproximateLevelOption(level.ToDisplayName(), level));
        }

        SortOptions.Add(new ConsumableSortOption("Name", ConsumableSortField.Name));
        SortOptions.Add(
            new ConsumableSortOption("Category", ConsumableSortField.Category));
        SortOptions.Add(
            new ConsumableSortOption(
                "Manufacturer",
                ConsumableSortField.Manufacturer));
        SortOptions.Add(
            new ConsumableSortOption(
                "Stock status",
                ConsumableSortField.StockStatus));
        SortOptions.Add(
            new ConsumableSortOption(
                "Expiration date",
                ConsumableSortField.ExpirationDate));
        SortOptions.Add(
            new ConsumableSortOption(
                "Purchase date",
                ConsumableSortField.PurchaseDate));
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

    public event EventHandler? NewConsumableRequested;

    public event EventHandler<int>? EditConsumableRequested;

    public event EventHandler? ManageCategoriesRequested;

    public event EventHandler<int>? AddToolRelationshipRequested;

    public event EventHandler<ToolConsumableRelationshipDto>?
        EditToolRelationshipRequested;

    public event EventHandler<int>? OpenToolRequested;

    public ObservableCollection<ToolConsumableRelationshipViewModel>
        RelatedTools
    { get; } = new();

    public ObservableCollection<WorkshopLookupValueDto> Categories { get; } = new();

    public ObservableCollection<LookupItemDto> Manufacturers { get; } = new();

    public ObservableCollection<ConsumableTrackingModeOption> TrackingModes { get; } =
        new();

    public ObservableCollection<ConsumableStockStateOption> StockStates { get; } =
        new();

    public ObservableCollection<WorkshopLookupValueDto> StorageLocations { get; } =
        new();

    public ObservableCollection<ConsumableExpirationStateOption> ExpirationStates
    {
        get;
    } = new();

    public ObservableCollection<ConsumableSortOption> SortOptions { get; } = new();

    public ObservableCollection<ConsumableApproximateLevelOption> ApproximateLevels
    {
        get;
    } = new();

    public string SummaryText => Consumables.Count == 1
        ? "1 consumable shown"
        : $"{Consumables.Count} consumables shown";

    public string FilterSummaryText
    {
        get
        {
            var preset = NeedsRestockOnly ? "Low or Out of Stock"
                : SelectedStockStateFilter?.StockState == ConsumableStockState.LowStock
                    ? "Low Stock (excludes out of stock)"
                : SelectedStockStateFilter?.DisplayName
                    ?? SelectedExpirationStateFilter?.DisplayName
                    ?? "All Consumables";
            return $"Preset: {preset}" + (HasAdditionalFilters ? " · Additional filters active" : "");
        }
    }

    private bool HasAdditionalFilters => !string.IsNullOrWhiteSpace(SearchText)
        || SelectedCategoryFilter is not null || SelectedManufacturerFilter is not null
        || SelectedTrackingModeFilter is not null || SelectedStorageLocationFilter is not null
        || ((NeedsRestockOnly || SelectedStockStateFilter is not null) && SelectedExpirationStateFilter is not null);

    public bool CanChangeInventory => !IsBusy && !IsMutating && !_isLoadingDetails;
    public bool CanChangeQuantity => CanChangeInventory && IsExactQuantity;
    public bool CanSubtractOne => CanChangeQuantity && SelectedConsumableDetails?.CurrentQuantity >= 1;
    public bool CanChangeLevel => CanChangeInventory && IsApproximateLevel;
    public string QuantityRestrictionText => SelectedConsumableDetails?.CurrentQuantity switch
    {
        0 => "Stock is zero. Add stock with +1 or Set before using -1 or Use one. Quantity cannot go below zero.",
        < 1 => "-1 and Use one require at least 1 unit. For fractional stock, use Set. Quantity cannot go below zero.",
        _ => "-1 and Use one subtract 1 in the displayed unit. Quantity cannot go below zero."
    };

    public bool HasConsumables => Consumables.Count > 0;

    public bool HasNoConsumables => Consumables.Count == 0 && !IsBusy;

    public bool OutsideFilters => _externalConsumableId.HasValue && HasSelectedConsumableDetails;

    // The All view owns its rows, but uses the same focused reads and mutation commands.
    internal Func<CancellationToken, Task>? RefreshInventory { get; set; }

    internal Task ShowInventoryDetailsAsync(int? id, CancellationToken token)
    {
        _refreshDebounce?.Cancel();
        ++_refreshVersion;
        ++_lookupLoadVersion;
        _suppressSelectedDetailsLoad = true;
        try { SelectedConsumable = null; }
        finally { _suppressSelectedDetailsLoad = false; }
        _externalConsumableId = null;
        if (SelectedConsumableDetails?.Id != id || id is null)
        {
            ClearSelectedDetails();
        }
        IsBusy = false;
        return id is int key ? LoadDetailsCoreAsync(key, token) : Task.CompletedTask;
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

    public bool HasSelectedConsumableDetails => SelectedConsumableDetails is not null;

    public bool HasNoSelectedConsumableDetails => SelectedConsumableDetails is null;

    public bool HasRelatedTools => RelatedTools.Count > 0;

    public bool HasNoRelatedTools => RelatedTools.Count == 0;

    public bool IsExactQuantity =>
        SelectedConsumableDetails?.IsExactQuantity == true;

    public bool IsApproximateLevel =>
        SelectedConsumableDetails?.IsApproximateLevel == true;

    public bool IsNotTracked =>
        SelectedConsumableDetails?.IsNotTracked == true;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
        {
            return;
        }

        IsBusy = true;
        StatusText = "Loading consumables";
        try
        {
            if (!await LoadLookupsAsync(cancellationToken)) return;
            _isInitialized = true;
            await RefreshCoreAsync(cancellationToken);
        }
        finally
        {
            IsBusy = false;
            NotifyStateChanged();
        }
    }

    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        ++_refreshVersion;
        _refreshDebounce?.Cancel();
        if (!_isInitialized)
        {
            await InitializeAsync(cancellationToken);
            return;
        }

        if (!await LoadLookupsAsync(cancellationToken)) return;
        await RefreshCoreAsync(cancellationToken);
    }

    public Task ShowLowStockViewAsync(
        CancellationToken cancellationToken = default)
    {
        return ShowStockPresetAsync(
            ConsumableStockState.LowStock,
            needsRestockOnly: false,
            expirationState: null,
            cancellationToken);
    }

    public Task ShowStockStateAsync(
        ConsumableStockState stockState,
        CancellationToken cancellationToken = default)
    {
        return ShowStockPresetAsync(
            stockState,
            needsRestockOnly: false,
            expirationState: null,
            cancellationToken);
    }

    public Task ShowExpirationStateAsync(
        ConsumableExpirationState expirationState,
        CancellationToken cancellationToken = default)
    {
        return ShowStockPresetAsync(
            stockState: null,
            needsRestockOnly: false,
            expirationState,
            cancellationToken);
    }

    public async Task OpenConsumableDetailsAsync(
        int consumableId,
        CancellationToken cancellationToken = default)
    {
        if (!_isInitialized)
        {
            await InitializeAsync(cancellationToken);
        }

        _suppressSelectedDetailsLoad = true;
        try
        {
            SelectedConsumable = Consumables.FirstOrDefault(
                consumable => consumable.Id == consumableId);
            _externalConsumableId = SelectedConsumable is null ? consumableId : null;
        }
        finally
        {
            _suppressSelectedDetailsLoad = false;
        }

        await LoadDetailsCoreAsync(consumableId, cancellationToken);
        if (SelectedConsumableDetails?.Id == consumableId && !cancellationToken.IsCancellationRequested)
            IsDetailsOpen = true;
    }

    public async Task LoadThumbnailAsync(
        ConsumableListItemViewModel consumable,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consumable);
        if (!consumable.HasPhoto
            || consumable.ThumbnailLeaseHeld
            || _thumbnailCache is null)
        {
            return;
        }

        consumable.ThumbnailLeaseHeld = true;
        try
        {
            var thumbnail = await _thumbnailCache.AcquireAsync(
                consumable.Id,
                cancellationToken);
            if (!consumable.ThumbnailLeaseHeld)
            {
                if (thumbnail is not null)
                {
                    _thumbnailCache.Release(consumable.Id);
                }

                return;
            }

            consumable.Thumbnail = thumbnail;
            if (thumbnail is null)
            {
                consumable.ThumbnailLeaseHeld = false;
            }
        }
        catch (OperationCanceledException)
        {
            consumable.ThumbnailLeaseHeld = false;
        }
        catch (Exception ex)
        {
            consumable.ThumbnailLeaseHeld = false;
            _logger.LogWarning(
                ex,
                "Could not load the thumbnail for consumable {ConsumableId}.",
                consumable.Id);
        }
    }

    public void ReleaseThumbnail(ConsumableListItemViewModel consumable)
    {
        ArgumentNullException.ThrowIfNull(consumable);
        if (!consumable.ThumbnailLeaseHeld)
        {
            return;
        }

        consumable.ThumbnailLeaseHeld = false;
        consumable.Thumbnail = null;
        _thumbnailCache?.Release(consumable.Id);
    }

    [RelayCommand]
    private Task RefreshAsync(CancellationToken cancellationToken) =>
        ReloadAsync(cancellationToken);

    [RelayCommand]
    private async Task OpenSelectedPhotoAsync(CancellationToken cancellationToken)
    {
        if (_photoPreviewService is null
            || _selectedPhotoContent is null
            || SelectedConsumableDetails is null)
        {
            return;
        }

        var details = SelectedConsumableDetails;
        var content = _selectedPhotoContent;
        try
        {
            if (!await _photoPreviewService.ShowAsync($"{details.Name} photo", content, cancellationToken)
                && ReferenceEquals(details, SelectedConsumableDetails))
            {
                _selectedPhotoContent = null;
                details.SetPhoto(null, unavailable: true);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not open the consumable photo preview.");
            if (ReferenceEquals(details, SelectedConsumableDetails))
            {
                _selectedPhotoContent = null;
                details.SetPhoto(null, unavailable: true);
            }
        }
    }

    [RelayCommand]
    private async Task RetrySelectedPhotoAsync(CancellationToken cancellationToken)
    {
        if (SelectedConsumableDetails is { CanRetryPhoto: true } details)
            await LoadSelectedPhotoAsync(details, cancellationToken);
    }

    private async Task LoadSelectedPhotoAsync(ConsumableDetailsSummaryViewModel details, CancellationToken cancellationToken)
    {
        if (_photoService is null) return;
        var version = ++_photoLoadVersion;
        var detailsVersion = _detailsLoadVersion;
        bool IsCurrent() => version == _photoLoadVersion && detailsVersion == _detailsLoadVersion
            && ReferenceEquals(details, SelectedConsumableDetails) && !cancellationToken.IsCancellationRequested;
        details.BeginPhotoLoad();
        _selectedPhotoContent = null;
        IImage? bitmap = null;
        try
        {
            var photo = await _photoService.GetAsync(details.Id, cancellationToken);
            if (!IsCurrent()) return;
            var unavailable = photo is not null
                && (_photoBitmaps?.TryCreate(photo.Content, out bitmap) != true || bitmap is null);
            if (!IsCurrent()) return;
            _selectedPhotoContent = unavailable ? null : photo?.Content;
            details.SetPhoto(bitmap, unavailable);
            bitmap = null; // Ownership passes to the selected details.
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not load the photo for consumable {ConsumableId}.", details.Id);
            if (IsCurrent()) details.SetPhoto(null, unavailable: true);
        }
        finally
        {
            (bitmap as IDisposable)?.Dispose();
            if (version == _photoLoadVersion && detailsVersion == _detailsLoadVersion
                && ReferenceEquals(details, SelectedConsumableDetails)
                && details.IsLoadingPhoto) details.SetPhoto(null, unavailable: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanChangeInventory))]
    private void NewConsumable() =>
        RunIfAvailable(() => NewConsumableRequested?.Invoke(this, EventArgs.Empty));

    [RelayCommand(CanExecute = nameof(CanChangeInventory))]
    private void ManageCategories() =>
        RunIfAvailable(() => ManageCategoriesRequested?.Invoke(this, EventArgs.Empty));

    [RelayCommand(CanExecute = nameof(CanChangeInventory))]
    private void Edit(ConsumableListItemViewModel? consumable)
    {
        if (CanChangeInventory && consumable is not null)
        {
            EditConsumableRequested?.Invoke(this, consumable.Id);
        }
    }

    [RelayCommand(CanExecute = nameof(CanChangeInventory))]
    private void AddToolRelationship()
    {
        if (CanChangeInventory && SelectedConsumableDetails is not null)
        {
            AddToolRelationshipRequested?.Invoke(
                this,
                SelectedConsumableDetails.Id);
        }
    }

    [RelayCommand(CanExecute = nameof(CanChangeInventory))]
    private void EditToolRelationship(
        ToolConsumableRelationshipViewModel? relationship)
    {
        if (CanChangeInventory && relationship is not null)
        {
            EditToolRelationshipRequested?.Invoke(
                this,
                relationship.Relationship);
        }
    }

    [RelayCommand]
    private void OpenTool(
        ToolConsumableRelationshipViewModel? relationship)
    {
        if (relationship is not null)
        {
            OpenToolRequested?.Invoke(this, relationship.ToolId);
        }
    }

    [RelayCommand(CanExecute = nameof(CanChangeInventory))]
    private Task RemoveToolRelationshipAsync(
        ToolConsumableRelationshipViewModel? relationship,
        CancellationToken cancellationToken) =>
        RunExclusiveMutationAsync(() => RemoveToolRelationshipCoreAsync(relationship, cancellationToken));

    private async Task RemoveToolRelationshipCoreAsync(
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
                + $"relationship to \"{relationship.ToolName}\"? "
                + "Neither the consumable nor tool will be deleted.",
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

            await LoadRelatedToolsAsync(
                relationship.ConsumableId,
                cancellationToken);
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
    private async Task ViewDetailsAsync(
        ConsumableListItemViewModel? consumable,
        CancellationToken cancellationToken)
    {
        if (consumable is null)
        {
            return;
        }

        _suppressSelectedDetailsLoad = true;
        try
        {
            SelectedConsumable = consumable;
            _externalConsumableId = null;
        }
        finally
        {
            _suppressSelectedDetailsLoad = false;
        }

        await LoadDetailsCoreAsync(consumable.Id, cancellationToken);
        if (SelectedConsumableDetails?.Id == consumable.Id) IsDetailsOpen = true;
    }

    [RelayCommand(CanExecute = nameof(CanChangeInventory))]
    private Task DeleteAsync(
        ConsumableListItemViewModel? consumable,
        CancellationToken cancellationToken) =>
        RunExclusiveMutationAsync(() => DeleteCoreAsync(consumable, cancellationToken));

    private async Task DeleteCoreAsync(
        ConsumableListItemViewModel? consumable,
        CancellationToken cancellationToken)
    {
        if (consumable is null)
        {
            return;
        }

        int relatedToolCount;
        try
        {
            relatedToolCount =
                await _workshop.CountRelatedToolsForConsumableAsync(
                    consumable.Id,
                    cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _dialogs.ShowErrorAsync(
                "Could not inspect consumable relationships",
                "Related tools could not be checked. The consumable was not deleted.",
                ex);
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "Delete consumable",
            WorkshopRelationshipDeletionMessages.ForConsumable(
                consumable.Name,
                relatedToolCount),
            "Delete");
        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        StatusText = $"Deleting {consumable.Name}";
        try
        {
            if (!await _workshop.DeleteConsumableAsync(
                    consumable.Id,
                    cancellationToken))
            {
                await _dialogs.ShowErrorAsync(
                    "Could not delete consumable",
                    "The selected consumable no longer exists.");
                return;
            }

            ReplaceSelectedDetails(null);
            _selectedPhotoContent = null;
            await (RefreshInventory?.Invoke(cancellationToken) ?? RefreshCoreAsync(cancellationToken));
            StatusText = "Consumable deleted";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Could not delete consumable";
            await _dialogs.ShowErrorAsync(
                "Could not delete consumable",
                "The consumable could not be deleted.",
                ex);
        }
        finally
        {
            IsBusy = false;
        }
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
    private Task ShowLowStockAsync(CancellationToken cancellationToken) =>
        ShowLowStockViewAsync(cancellationToken);

    [RelayCommand]
    private Task ShowAllConsumablesAsync(CancellationToken cancellationToken) =>
        ShowStockPresetAsync(null, false, null, cancellationToken);

    private Task ShowStockPresetAsync(
        ConsumableStockState? stockState,
        bool needsRestockOnly,
        ConsumableExpirationState? expirationState,
        CancellationToken cancellationToken)
    {
        _refreshDebounce?.Cancel();
        _suppressRefresh = true;
        try
        {
            ResetFilters();
            SelectedStockStateFilter = stockState.HasValue
                ? StockStates.First(option =>
                    option.StockState == stockState.Value)
                : null;
            NeedsRestockOnly = needsRestockOnly;
            SelectedExpirationStateFilter = expirationState.HasValue
                ? ExpirationStates.First(option =>
                    option.ExpirationState == expirationState.Value)
                : null;
        }
        finally
        {
            _suppressRefresh = false;
        }

        return _isInitialized
            ? RefreshCoreAsync(cancellationToken)
            : InitializeAsync(cancellationToken);
    }

    private void ResetFilters()
    {
        SearchText = null;
        SelectedCategoryFilter = null;
        SelectedManufacturerFilter = null;
        SelectedTrackingModeFilter = null;
        SelectedStockStateFilter = null;
        NeedsRestockOnly = false;
        SelectedStorageLocationFilter = null;
        SelectedExpirationStateFilter = null;
        SortDescending = false;
        SelectedSortOption = SortOptions.FirstOrDefault();
    }

    [RelayCommand(CanExecute = nameof(CanChangeQuantity))]
    private Task IncreaseQuantityAsync(CancellationToken cancellationToken) =>
        !CanChangeQuantity ? Task.CompletedTask : RunQuickActionAsync(
            id => _workshop.AdjustConsumableQuantityAsync(
                id,
                1,
                cancellationToken),
            "Quantity increased",
            cancellationToken);

    [RelayCommand(CanExecute = nameof(CanSubtractOne))]
    private Task DecreaseQuantityAsync(CancellationToken cancellationToken) =>
        !CanSubtractOne ? Task.CompletedTask : RunQuickActionAsync(
            id => _workshop.AdjustConsumableQuantityAsync(
                id,
                -1,
                cancellationToken),
            "Quantity decreased",
            cancellationToken);

    [RelayCommand(CanExecute = nameof(CanSubtractOne))]
    private Task UseOneAsync(CancellationToken cancellationToken) =>
        !CanSubtractOne ? Task.CompletedTask : RunQuickActionAsync(
            id => _workshop.AdjustConsumableQuantityAsync(
                id,
                -1,
                cancellationToken),
            "One unit used",
            cancellationToken);

    [RelayCommand(CanExecute = nameof(CanChangeQuantity))]
    private async Task SetQuantityAsync(CancellationToken cancellationToken)
    {
        if (!CanChangeQuantity) return;
        if (!decimal.TryParse(
                SetQuantityText,
                NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.CurrentCulture,
                out var quantity)
            && !decimal.TryParse(
                SetQuantityText,
                NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out quantity)
            || quantity < 0)
        {
            await _dialogs.ShowErrorAsync(
                "Could not set quantity",
                "Quantity must be a valid non-negative number.");
            return;
        }

        await RunQuickActionAsync(
            id => _workshop.SetConsumableQuantityAsync(
                id,
                quantity,
                cancellationToken),
            "Quantity updated",
            cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanChangeLevel))]
    private Task SetApproximateLevelAsync(CancellationToken cancellationToken)
    {
        var level = SelectedQuickApproximateLevel?.ApproximateLevel;
        if (!CanChangeLevel || level is null)
        {
            return Task.CompletedTask;
        }

        return RunQuickActionAsync(
            id => _workshop.SetConsumableApproximateLevelAsync(
                id,
                level.Value,
                cancellationToken),
            "Stock level updated",
            cancellationToken);
    }

    [RelayCommand]
    private async Task OpenProductUrlAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedConsumableDetails?.ProductUrl))
        {
            return;
        }

        if (!await _externalLinks.OpenAsync(SelectedConsumableDetails.ProductUrl))
        {
            await _dialogs.ShowErrorAsync(
                "Could not open link",
                "The product URL is missing or is not a valid HTTP/HTTPS URL.");
        }
    }

    private async Task RunExclusiveMutationAsync(Func<Task> action)
    {
        if (!CanChangeInventory) return;
        IsMutating = true;
        try { await action(); }
        finally { IsMutating = false; }
    }

    private void RunIfAvailable(Action action)
    {
        if (CanChangeInventory) action();
    }

    private async Task RunQuickActionAsync(
        Func<int, Task<WorkshopSaveResult<Consumable>>> action,
        string successMessage,
        CancellationToken cancellationToken)
    {
        if (!CanChangeInventory || SelectedConsumableDetails is null)
        {
            return;
        }

        var consumableId = SelectedConsumableDetails.Id;
        IsMutating = true;
        IsBusy = true;
        StatusText = "Updating stock";
        try
        {
            var result = await action(consumableId);
            if (!result.IsSuccess)
            {
                var message = result.IsMissing
                    ? "The selected consumable no longer exists."
                    : string.Join(
                        " ",
                        result.Validation.Errors.Select(error => error.Message));
                await _dialogs.ShowErrorAsync("Could not update stock", message);
                StatusText = "Could not update stock";
                return;
            }

            await (RefreshInventory?.Invoke(cancellationToken) ?? RefreshCoreAsync(cancellationToken));
            StatusText = successMessage;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Could not update stock";
            await _dialogs.ShowErrorAsync(
                "Could not update stock",
                "The stock value could not be updated.",
                ex);
        }
        finally
        {
            IsBusy = false;
            IsMutating = false;
        }
    }

    private async Task LoadDetailsCoreAsync(
        int consumableId,
        CancellationToken cancellationToken)
    {
        var loadVersion = ++_detailsLoadVersion;
        _isLoadingDetails = true;
        IsBusy = true;
        StatusText = "Loading consumable";
        try
        {
            var detailsTask = _workshop.GetConsumableDetailsAsync(
                consumableId,
                cancellationToken);
            var relationshipsTask =
                _workshop.ListToolConsumableRelationshipsForConsumableAsync(
                    consumableId,
                    cancellationToken);
            await Task.WhenAll(detailsTask, relationshipsTask);

            var details = await detailsTask;
            var relationships = await relationshipsTask;
            if (loadVersion != _detailsLoadVersion || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (details is null)
            {
                ReplaceSelectedDetails(null);
                _selectedPhotoContent = null;
                ReplaceRelatedTools([]);
                await _dialogs.ShowErrorAsync(
                    "Consumable not found",
                    "The selected consumable no longer exists.");
                return;
            }

            _selectedPhotoContent = null;
            var summary = new ConsumableDetailsSummaryViewModel(details, _currencyOptions);
            ReplaceSelectedDetails(summary);
            ReplaceRelatedTools(relationships);
            SetQuantityText = details.CurrentQuantity?.ToString(
                "0.############################",
                CultureInfo.CurrentCulture);
            SelectedQuickApproximateLevel = ApproximateLevels.FirstOrDefault(
                level => level.ApproximateLevel == details.ApproximateLevel);
            StatusText = "Ready";
            _isLoadingDetails = false;
            IsBusy = false;
            NotifyStateChanged();
            _ = LoadSelectedPhotoAsync(summary, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (loadVersion == _detailsLoadVersion)
            {
                StatusText = "Could not load consumable";
                await _dialogs.ShowErrorAsync(
                    "Could not load consumable",
                    "The selected consumable details could not be loaded.",
                    ex);
            }
        }
        finally
        {
            if (loadVersion == _detailsLoadVersion)
            {
                _isLoadingDetails = false;
                IsBusy = false;
                NotifyStateChanged();
            }
        }
    }

    private async Task LoadRelatedToolsAsync(
        int consumableId,
        CancellationToken cancellationToken)
    {
        var relationships =
            await _workshop.ListToolConsumableRelationshipsForConsumableAsync(
                consumableId,
                cancellationToken);
        if (SelectedConsumableDetails?.Id == consumableId && !cancellationToken.IsCancellationRequested)
            ReplaceRelatedTools(relationships);
    }

    private void ReplaceRelatedTools(
        IReadOnlyList<ToolConsumableRelationshipDto> relationships)
    {
        RelatedTools.Clear();
        foreach (var relationship in relationships)
        {
            RelatedTools.Add(
                new ToolConsumableRelationshipViewModel(relationship));
        }

        OnPropertyChanged(nameof(HasRelatedTools));
        OnPropertyChanged(nameof(HasNoRelatedTools));
    }

    private async Task<bool> LoadLookupsAsync(CancellationToken cancellationToken)
    {
        var version = ++_lookupLoadVersion;
        var categories = await _workshopLookups.ListAsync(WorkshopLookupType.ConsumableCategory, activeOnly: false, cancellationToken);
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
            SelectedStorageLocationFilter =
                FindById(StorageLocations, storageLocationId);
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
        IsBusy = true;
        StatusText = "Loading consumables";
        try
        {
            var consumables = await _workshop.ListConsumableItemsAsync(
                new ConsumableListQuery
                {
                    SearchText = SearchText,
                    CategoryId = SelectedCategoryFilter?.Id,
                    ManufacturerId = SelectedManufacturerFilter?.Id,
                    TrackingMode = SelectedTrackingModeFilter?.TrackingMode,
                    StockState = SelectedStockStateFilter?.StockState,
                    NeedsRestockOnly = NeedsRestockOnly,
                    StorageLocationId = SelectedStorageLocationFilter?.Id,
                    ExpirationState =
                        SelectedExpirationStateFilter?.ExpirationState,
                    SortBy = SelectedSortOption?.Field ?? ConsumableSortField.Name,
                    SortDirection = SortDescending
                        ? SortDirection.Descending
                        : SortDirection.Ascending
                },
                cancellationToken);

            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            ReleaseAllThumbnails();
            _thumbnailCache?.Clear();
            var selectedId = SelectedConsumable?.Id ?? _externalConsumableId;
            _suppressSelectedDetailsLoad = true;
            try
            {
                Consumables = new ObservableCollection<ConsumableListItemViewModel>(
                    consumables.Select(item => new ConsumableListItemViewModel(item)));
                SelectedConsumable = Consumables.FirstOrDefault(item => item.Id == selectedId);
                if (SelectedConsumable is not null) _externalConsumableId = null;
            }
            finally { _suppressSelectedDetailsLoad = false; }
            if (SelectedConsumable is not null || _externalConsumableId.HasValue)
                await LoadDetailsCoreAsync(selectedId!.Value, cancellationToken);
            else
                ClearSelectedDetails();
            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            StatusText = "Ready";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            StatusText = "Could not load consumables";
            await _dialogs.ShowErrorAsync(
                "Could not load consumables",
                "The consumables inventory could not be loaded.",
                ex);
        }
        finally
        {
            if (version == _refreshVersion)
            {
                IsBusy = false;
                NotifyStateChanged();
            }
        }
    }

    private void RequestRefresh()
    {
        NotifyStateChanged();
        if (!_isInitialized || _suppressRefresh)
        {
            return;
        }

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

    private void NotifyStateChanged()
    {
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(FilterSummaryText));
        OnPropertyChanged(nameof(HasConsumables));
        OnPropertyChanged(nameof(HasNoConsumables));
        OnPropertyChanged(nameof(HasSelectedConsumableDetails));
        OnPropertyChanged(nameof(HasNoSelectedConsumableDetails));
        OnPropertyChanged(nameof(IsExactQuantity));
        OnPropertyChanged(nameof(IsApproximateLevel));
        OnPropertyChanged(nameof(IsNotTracked));
        OnPropertyChanged(nameof(HasRelatedTools));
        OnPropertyChanged(nameof(HasNoRelatedTools));
        OnPropertyChanged(nameof(CanChangeInventory));
        OnPropertyChanged(nameof(CanChangeQuantity));
        OnPropertyChanged(nameof(CanSubtractOne));
        OnPropertyChanged(nameof(CanChangeLevel));
        OnPropertyChanged(nameof(QuantityRestrictionText));
        IncreaseQuantityCommand.NotifyCanExecuteChanged();
        DecreaseQuantityCommand.NotifyCanExecuteChanged();
        UseOneCommand.NotifyCanExecuteChanged();
        SetQuantityCommand.NotifyCanExecuteChanged();
        SetApproximateLevelCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
        EditCommand.NotifyCanExecuteChanged();
        NewConsumableCommand.NotifyCanExecuteChanged();
        ManageCategoriesCommand.NotifyCanExecuteChanged();
        AddToolRelationshipCommand.NotifyCanExecuteChanged();
        EditToolRelationshipCommand.NotifyCanExecuteChanged();
        RemoveToolRelationshipCommand.NotifyCanExecuteChanged();
    }

    partial void OnSearchTextChanged(string? value) => RequestRefresh();

    partial void OnSelectedCategoryFilterChanged(WorkshopLookupValueDto? value) =>
        RequestRefresh();

    partial void OnSelectedManufacturerFilterChanged(LookupItemDto? value) =>
        RequestRefresh();

    partial void OnSelectedTrackingModeFilterChanged(
        ConsumableTrackingModeOption? value) => RequestRefresh();

    partial void OnSelectedStockStateFilterChanged(
        ConsumableStockStateOption? value)
    {
        if (value is not null)
        {
            NeedsRestockOnly = false;
        }

        RequestRefresh();
    }

    partial void OnNeedsRestockOnlyChanged(bool value)
    {
        if (value) SelectedStockStateFilter = null;
        RequestRefresh();
    }

    partial void OnSelectedStorageLocationFilterChanged(
        WorkshopLookupValueDto? value) => RequestRefresh();

    partial void OnSelectedExpirationStateFilterChanged(
        ConsumableExpirationStateOption? value) => RequestRefresh();

    partial void OnSelectedSortOptionChanged(ConsumableSortOption? value) =>
        RequestRefresh();

    partial void OnSortDescendingChanged(bool value) => RequestRefresh();

    partial void OnSelectedConsumableChanged(ConsumableListItemViewModel? value)
    {
        if (_suppressSelectedDetailsLoad)
        {
            return;
        }

        _externalConsumableId = null;
        ClearSelectedDetails();

        if (value is null)
        {
            IsBusy = false;
            StatusText = "Ready";
            return;
        }

        _ = LoadDetailsCoreAsync(value.Id, CancellationToken.None);
    }

    partial void OnSelectedConsumableDetailsChanged(
        ConsumableDetailsSummaryViewModel? value)
    {
        OnPropertyChanged(nameof(OutsideFilters));
        if (value is null) IsDetailsOpen = false;
        NotifyStateChanged();
    }

    partial void OnIsBusyChanged(bool value) => NotifyStateChanged();

    partial void OnIsMutatingChanged(bool value) => NotifyStateChanged();

    private void ClearSelectedDetails()
    {
        ++_detailsLoadVersion;
        _isLoadingDetails = false;
        ReplaceSelectedDetails(null);
        _selectedPhotoContent = null;
        ReplaceRelatedTools([]);
    }

    private void OnLocalCurrencyChanged(
        object? sender,
        LocalCurrencyChangedEventArgs e)
    {
        SelectedConsumableDetails?.NotifyLocalCurrencyChanged();
    }

    private void ReplaceSelectedDetails(
        ConsumableDetailsSummaryViewModel? details)
    {
        var previous = SelectedConsumableDetails;
        SelectedConsumableDetails = details;
        previous?.Dispose();
    }

    private void ReleaseAllThumbnails()
    {
        foreach (var consumable in Consumables)
        {
            ReleaseThumbnail(consumable);
        }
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

    public void Dispose()
    {
        ++_detailsLoadVersion;
        ++_photoLoadVersion;
        _refreshDebounce?.Cancel();
        _refreshDebounce?.Dispose();
        _localCurrencySettings.LocalCurrencyChanged -= OnLocalCurrencyChanged;
        ReleaseAllThumbnails();
        ReplaceSelectedDetails(null);
        _selectedPhotoContent = null;
    }
}
