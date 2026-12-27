using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Currencies;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.ModelKits;
using StashAndBench.Desktop.Configuration;
using StashAndBench.Desktop.Services;
using StashAndBench.Domain.Enums;
using StashAndBench.Domain.ValueObjects;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class KitsListViewModel : PageViewModelBase
{
    // Filter-only choices. Persisted lookup IDs are positive; zero means no assignment.
    private static readonly LookupItemDto WithoutScale = new(0, "Unspecified (no scale)", true);
    private static readonly LookupItemDto WithoutKitKind = new(0, "Unspecified (no kit kind)", true);
    private readonly IUserDialogService _dialogs;
    private readonly IExternalLinkService _externalLinks;
    private readonly CurrencyOptions _currencyOptions;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;
    private readonly IKitLookupService _lookups;
    private readonly IModelKitService _modelKitService;
    private readonly TimeProvider _timeProvider;
    private readonly DesktopSettingsStore? _settings;
    private CancellationTokenSource? _refreshDebounce;
    private bool _isInitialized;
    private bool _suppressRefresh;
    private bool _suppressSelectedKitDetailsLoad;
    private int _detailsLoadVersion;
    private long _lookupLoadVersion;
    private long _refreshVersion;
    private bool _hasAnyKits;
    private bool _hasLoadedKits;
    private bool _isRefreshing;
    private bool _isLoadingDetails;
    private bool _isMutating;

    [ObservableProperty]
    private bool includeTrashed;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string? searchText;

    [ObservableProperty]
    private LookupItemDto? selectedManufacturerFilter;

    [ObservableProperty]
    private KitStatusLookupItemDto? selectedStatusFilter;

    [ObservableProperty]
    private LookupItemDto? selectedScaleFilter;

    [ObservableProperty]
    private LookupItemDto? selectedKitKindFilter;

    [ObservableProperty]
    private LookupItemDto? selectedSellerFilter;

    [ObservableProperty]
    private ExternalLinkFilterOption? selectedExternalLinkFilter;

    [ObservableProperty]
    private ModelKitSortOption? selectedSortOption;

    [ObservableProperty]
    private bool sortDescending;

    [ObservableProperty]
    private KitListItemViewModel? selectedKit;

    [ObservableProperty]
    private KitDetailsSummaryViewModel? selectedKitDetails;

    [ObservableProperty]
    private string statusText = "Ready";

    public KitsListViewModel(
        IModelKitService modelKitService,
        IKitLookupService lookups,
        IUserDialogService dialogs,
        IExternalLinkService externalLinks,
        CurrencyOptions options,
        ILocalCurrencySettingsService localCurrencySettings,
        TimeProvider timeProvider,
        DesktopSettingsStore? settings = null)
        : base("Kits", "Collection overview")
    {
        _modelKitService = modelKitService;
        _lookups = lookups;
        _dialogs = dialogs;
        _externalLinks = externalLinks;
        _currencyOptions = options;
        _localCurrencySettings = localCurrencySettings;
        _timeProvider = timeProvider;
        _settings = settings;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
        _localCurrencySettings.LocalCurrencyChanged += OnLocalCurrencyChanged;

        foreach (var status in _lookups.ListKitStatuses())
        {
            Statuses.Add(status);
        }

        SortOptions.Add(new ModelKitSortOption("Name", ModelKitSortField.Name));
        SortOptions.Add(new ModelKitSortOption("Manufacturer", ModelKitSortField.Manufacturer));
        SortOptions.Add(new ModelKitSortOption("Scale", ModelKitSortField.Scale));
        SortOptions.Add(new ModelKitSortOption("Kit kind", ModelKitSortField.KitKind));
        SortOptions.Add(new ModelKitSortOption("Status", ModelKitSortField.Status));
        SortOptions.Add(new ModelKitSortOption("Bought date", ModelKitSortField.BoughtDate));
        SortOptions.Add(new ModelKitSortOption("Seller", ModelKitSortField.Seller));
        SortOptions.Add(new ModelKitSortOption("Cost", ModelKitSortField.Cost));
        SortOptions.Add(new ModelKitSortOption("Updated", ModelKitSortField.UpdatedAt));
        SelectedSortOption = SortOptions[0];

        ExternalLinkFilters.Add(new ExternalLinkFilterOption("Any link state", null));
        ExternalLinkFilters.Add(new ExternalLinkFilterOption("With external link", true));
        ExternalLinkFilters.Add(new ExternalLinkFilterOption("Without external link", false));
        SelectedExternalLinkFilter = ExternalLinkFilters[0];
    }

    public event EventHandler? NewKitRequested;

    public event EventHandler<int>? EditKitRequested;

    public ObservableCollection<KitListItemViewModel> Kits { get; private set; } = new();

    public ObservableCollection<KitFilterIndicator> ActiveFilters { get; } = new();

    public ObservableCollection<LookupItemDto> Manufacturers { get; } = new();

    public ObservableCollection<LookupItemDto> Scales { get; } = new();

    public ObservableCollection<LookupItemDto> Sellers { get; } = new();

    public ObservableCollection<LookupItemDto> KitKinds { get; } = new();

    public ObservableCollection<KitStatusLookupItemDto> Statuses { get; } = new();

    public ObservableCollection<ModelKitSortOption> SortOptions { get; } = new();

    public ObservableCollection<ExternalLinkFilterOption> ExternalLinkFilters { get; } = new();

    public string SummaryText => $"{Kits.Count} kits shown";

    public string FilterSummaryText => HasActiveFilters ? "Filtered collection" : "All kits outside trash";

    public int TotalKits => Kits.Count;

    public int InProgressCount { get; private set; }

    public int CompletedCount { get; private set; }

    public bool HasKits => Kits.Count > 0;

    public bool HasNoKits => Kits.Count == 0 && !IsBusy;

    public bool IsEmptyCollection => HasNoKits && _hasLoadedKits && !_hasAnyKits;

    public bool HasNoMatches => HasNoKits && _hasLoadedKits && _hasAnyKits;

    public bool HasSelectedKitDetails => SelectedKitDetails is not null;

    public bool HasNoSelectedKitDetails => SelectedKitDetails is null;

    public string LocalCurrencyColumnHeader => "Local cost";

    public string LocalCurrencyDetailsLabel => "Local cost";

    public double NameColumnWidth => _settings?.ConfiguredKitNameColumnWidth ?? KitListLayout.DefaultNameColumnWidth;

    internal void SaveNameColumnWidth(double width) => _settings?.SaveKitNameColumnWidth(width);

    public bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(SearchText)
        || IncludeTrashed
        || SelectedManufacturerFilter is not null
        || SelectedStatusFilter is not null
        || SelectedScaleFilter is not null
        || SelectedKitKindFilter is not null
        || SelectedSellerFilter is not null
        || SelectedExternalLinkFilter?.HasExternalUrl is not null;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
        {
            return;
        }

        _isRefreshing = true;
        UpdateBusyState();
        StatusText = "Loading kits";

        try
        {
            if (!await LoadLookupsAsync(cancellationToken)) return;
            _isInitialized = true;
            await RefreshCoreAsync(cancellationToken);
        }
        finally
        {
            _isRefreshing = false;
            UpdateBusyState();
            OnSummaryChanged();
        }
    }

    public async Task ReloadAsync(CancellationToken cancellationToken = default, ScaleMergePreview? merge = null)
    {
        ++_refreshVersion;
        _refreshDebounce?.Cancel();
        if (merge is not null && SelectedScaleFilter?.Id == merge.Source.Id)
        {
            _suppressRefresh = true;
            try
            {
                SelectedScaleFilter = Scales.FirstOrDefault(scale => scale.Id == merge.Target.Id)
                    ?? new LookupItemDto(merge.Target.Id, merge.Target.Name, merge.Target.IsActive);
            }
            finally { _suppressRefresh = false; }
        }
        if (!_isInitialized)
        {
            await InitializeAsync(cancellationToken);
            return;
        }

        if (!await LoadLookupsAsync(cancellationToken)) return;
        await RefreshCoreAsync(cancellationToken);
    }

    public async Task ShowSummaryAsync(ModelKitListQuery query, CancellationToken cancellationToken = default)
    {
        ++_refreshVersion;
        _refreshDebounce?.Cancel();
        if (!await LoadLookupsAsync(cancellationToken)) return;
        _suppressRefresh = true;
        try
        {
            ResetFilters();
            SelectedStatusFilter = Statuses.FirstOrDefault(value => value.Status == query.Status);
            SelectedScaleFilter = query.OnlyWithoutScale ? WithoutScale
                : Scales.FirstOrDefault(value => value.Id == query.ScaleId);
            SelectedKitKindFilter = query.OnlyWithoutKitKind ? WithoutKitKind
                : KitKinds.FirstOrDefault(value => value.Id == query.KitKindId);
            // A drill-down starts a new result set; do not load an unrelated retained memo.
            SelectedKit = null;
            SelectedKitDetails = null;
            _isInitialized = true;
        }
        finally { _suppressRefresh = false; }
        UpdateActiveFilters();
        await RefreshCoreAsync(cancellationToken);
    }

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        ++_refreshVersion;
        _refreshDebounce?.Cancel();
        if (!_isInitialized)
        {
            if (!await LoadLookupsAsync(cancellationToken)) return;
            _isInitialized = true;
        }

        await RefreshCoreAsync(cancellationToken);
    }

    [RelayCommand]
    private void NewKit()
    {
        NewKitRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task ViewDetailsAsync(KitListItemViewModel? kit, CancellationToken cancellationToken)
    {
        if (kit is null)
        {
            return;
        }

        await SelectAndLoadKitDetailsAsync(kit, cancellationToken);
    }

    private async Task SelectAndLoadKitDetailsAsync(KitListItemViewModel kit, CancellationToken cancellationToken)
    {
        if (!ReferenceEquals(SelectedKit, kit))
        {
            SelectedKitDetails = null;
            _suppressSelectedKitDetailsLoad = true;

            try
            {
                SelectedKit = kit;
            }
            finally
            {
                _suppressSelectedKitDetailsLoad = false;
            }
        }

        await LoadKitDetailsAsync(kit, cancellationToken);
    }

    private async Task LoadKitDetailsAsync(KitListItemViewModel kit, CancellationToken cancellationToken)
    {
        var detailsLoadVersion = ++_detailsLoadVersion;

        _isLoadingDetails = true;
        UpdateBusyState();
        StatusText = $"Loading {kit.Name}";

        try
        {
            var details = await _modelKitService.GetDetailsAsync(kit.Id, cancellationToken);
            if (detailsLoadVersion != _detailsLoadVersion || SelectedKit?.Id != kit.Id)
            {
                return;
            }

            if (details is null)
            {
                SelectedKitDetails = null;
                StatusText = "Kit was not found";
                await _dialogs.ShowErrorAsync("Kit not found", "The selected kit no longer exists.");
                return;
            }

            SelectedKitDetails = new KitDetailsSummaryViewModel(details, _currencyOptions);
            StatusText = "Ready";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (detailsLoadVersion != _detailsLoadVersion)
            {
                return;
            }

            StatusText = "Failed to load kit details";
            SelectedKitDetails = null;
            await _dialogs.ShowErrorAsync("Failed to load kit", "The kit details could not be loaded.", ex);
        }
        finally
        {
            if (detailsLoadVersion == _detailsLoadVersion)
            {
                _isLoadingDetails = false;
                UpdateBusyState();
            }
        }
    }

    [RelayCommand]
    private void Edit(KitListItemViewModel? kit)
    {
        if (kit is not null)
        {
            EditKitRequested?.Invoke(this, kit.Id);
        }
    }

    [RelayCommand]
    private async Task DeleteAsync(KitListItemViewModel? kit, CancellationToken cancellationToken)
    {
        if (kit is null || kit.IsTrashed || _isMutating)
        {
            return;
        }

        _isMutating = true;
        UpdateBusyState();
        try
        {
            var confirmed = await _dialogs.ConfirmAsync(
                "Move kit to trash",
                $"Move \"{kit.Name}\" to trashed kits? You can recover it using Include trash and Restore to Stash.",
                "Move to trash");

            if (!confirmed) return;

            StatusText = $"Moving {kit.Name} to trash";

            var result = await _modelKitService.DeleteAsync(kit.Id, cancellationToken);
            if (!result.Succeeded)
            {
                StatusText = "Kit was not found";
                await _dialogs.ShowErrorAsync("Could not move kit", "The selected kit no longer exists.");
                return;
            }

            await RefreshCoreAsync(cancellationToken);
            StatusText = "Kit moved to trash";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Failed to move kit";
            await _dialogs.ShowErrorAsync("Could not move kit", "The kit could not be moved to trash.", ex);
        }
        finally
        {
            _isMutating = false;
            UpdateBusyState();
        }
    }

    [RelayCommand]
    private async Task RestoreAsync(KitListItemViewModel? kit, CancellationToken cancellationToken)
    {
        if (kit is null || !kit.IsTrashed || _isMutating) return;
        _isMutating = true;
        UpdateBusyState();
        try
        {
            if (!await _modelKitService.RestoreAsync(kit.Id, cancellationToken))
            {
                await _dialogs.ShowErrorAsync("Could not restore kit", "The kit no longer exists or is no longer in trash.");
                await RefreshCoreAsync(cancellationToken);
                return;
            }
            await RefreshCoreAsync(cancellationToken);
            StatusText = "Kit restored to Stash";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Failed to restore kit";
            await _dialogs.ShowErrorAsync("Could not restore kit", "The kit could not be restored.", ex);
        }
        finally
        {
            _isMutating = false;
            UpdateBusyState();
        }
    }

    [RelayCommand]
    private async Task OpenExternalLinkAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        bool opened;
        try { opened = await _externalLinks.OpenAsync(url); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Could not open external link";
            await _dialogs.ShowErrorAsync("Could not open link", "The external link could not be opened. Try again.", ex);
            return;
        }
        if (!opened)
        {
            StatusText = "Could not open external link";
            await _dialogs.ShowErrorAsync("Could not open link", "The external link is missing or is not a valid HTTP/HTTPS URL.");
            return;
        }

        StatusText = "External link opened";
    }

    [RelayCommand]
    private void SortBy(ModelKitSortField field)
    {
        var option = SortOptions.FirstOrDefault(sort => sort.Field == field);
        if (option is null) return;
        _suppressRefresh = true;
        try
        {
            SortDescending = SelectedSortOption?.Field == field && !SortDescending;
            SelectedSortOption = option;
        }
        finally
        {
            _suppressRefresh = false;
        }
        RequestRefresh();
    }

    [RelayCommand]
    private void ClearFilters()
    {
        _suppressRefresh = true;
        ResetFilters();
        _suppressRefresh = false;
        RequestRefresh();
    }

    private void ResetFilters()
    {
        SearchText = null;
        SelectedManufacturerFilter = null;
        SelectedStatusFilter = null;
        SelectedScaleFilter = null;
        SelectedKitKindFilter = null;
        SelectedSellerFilter = null;
        SelectedExternalLinkFilter = ExternalLinkFilters.FirstOrDefault();
        IncludeTrashed = false;
    }

    private async Task<bool> LoadLookupsAsync(CancellationToken cancellationToken)
    {
        var version = ++_lookupLoadVersion;
        var manufacturers = await _lookups.ListManufacturersAsync(false, cancellationToken);
        var scales = await _lookups.ListScalesAsync(false, cancellationToken);
        var sellers = await _lookups.ListSellersAsync(false, cancellationToken);
        var kinds = await _lookups.ListKitKindsAsync(false, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (version != _lookupLoadVersion) return false;

        _suppressRefresh = true;

        try
        {
            SelectedManufacturerFilter = LookupChoices.Replace(Manufacturers, manufacturers, SelectedManufacturerFilter, false);
            SelectedScaleFilter = ReplaceFilterChoices(Scales, scales, SelectedScaleFilter, WithoutScale, true);
            SelectedSellerFilter = LookupChoices.Replace(Sellers, sellers, SelectedSellerFilter, false);
            SelectedKitKindFilter = ReplaceFilterChoices(KitKinds, kinds, SelectedKitKindFilter, WithoutKitKind);
        }
        finally
        {
            _suppressRefresh = false;
        }
        return true;
    }

    private static LookupItemDto? ReplaceFilterChoices(ObservableCollection<LookupItemDto> target,
        IReadOnlyList<LookupItemDto> values, LookupItemDto? selected, LookupItemDto unassigned, bool scales = false)
    {
        var result = LookupChoices.Replace(target, values, selected?.Id == 0 ? null : selected, false, scales);
        target.Add(unassigned);
        return selected?.Id == 0 ? unassigned : result;
    }

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        var version = ++_refreshVersion;
        _isRefreshing = true;
        UpdateBusyState();
        StatusText = "Loading kits";

        try
        {
            var kits = await _modelKitService.ListAsync(
                new ModelKitListQuery
                {
                    SearchText = SearchText,
                    ManufacturerId = SelectedManufacturerFilter?.Id,
                    Status = SelectedStatusFilter?.Status,
                    ScaleId = SelectedScaleFilter is { Id: > 0 } scale ? scale.Id : null,
                    OnlyWithoutScale = SelectedScaleFilter?.Id == 0,
                    KitKindId = SelectedKitKindFilter is { Id: > 0 } kind ? kind.Id : null,
                    OnlyWithoutKitKind = SelectedKitKindFilter?.Id == 0,
                    SellerId = SelectedSellerFilter?.Id,
                    HasExternalUrl = SelectedExternalLinkFilter?.HasExternalUrl,
                    IncludeTrashed = IncludeTrashed,
                    SortBy = SelectedSortOption?.Field ?? ModelKitSortField.Name,
                    SortDirection = SortDescending ? SortDirection.Descending : SortDirection.Ascending
                },
                cancellationToken);

            var hasAnyKits = kits.Count > 0 || await _modelKitService.HasAnyAsync(cancellationToken);
            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            // Read selection at publication time: the user may select another row while the query runs.
            var selectedId = SelectedKit?.Id;
            _suppressSelectedKitDetailsLoad = true;

            try
            {
                Kits = new ObservableCollection<KitListItemViewModel>(kits.Select(kit => new KitListItemViewModel(kit)));
                OnPropertyChanged(nameof(Kits));
                SelectedKit = Kits.FirstOrDefault(kit => kit.Id == selectedId);
            }
            finally
            {
                _suppressSelectedKitDetailsLoad = false;
            }

            _hasAnyKits = hasAnyKits;
            _hasLoadedKits = true;
            InProgressCount = kits.Count(kit => kit.Status is KitStatus.Started or KitStatus.OnHold);
            CompletedCount = kits.Count(kit => kit.Status == KitStatus.Completed);
            if (SelectedKit is { } selected)
            {
                await LoadKitDetailsAsync(selected, cancellationToken);
            }
            else
            {
                ++_detailsLoadVersion;
                _isLoadingDetails = false;
                SelectedKitDetails = null;
            }
            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            StatusText = "Ready";
            OnSummaryChanged();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            StatusText = "Failed to load kits";
            await _dialogs.ShowErrorAsync("Failed to load kits", "The kit collection could not be loaded.", ex);
        }
        finally
        {
            if (version == _refreshVersion)
            {
                _isRefreshing = false;
                UpdateBusyState();
                OnSummaryChanged();
            }
        }
    }

    private void RequestRefresh()
    {
        UpdateActiveFilters();
        if (!_isInitialized || _suppressRefresh)
        {
            OnSummaryChanged();
            return;
        }

        ++_refreshVersion;
        _refreshDebounce?.Cancel();
        _refreshDebounce?.Dispose();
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
        OnPropertyChanged(nameof(TotalKits));
        OnPropertyChanged(nameof(InProgressCount));
        OnPropertyChanged(nameof(CompletedCount));
        OnPropertyChanged(nameof(HasKits));
        OnPropertyChanged(nameof(HasNoKits));
        OnPropertyChanged(nameof(IsEmptyCollection));
        OnPropertyChanged(nameof(HasNoMatches));
        OnPropertyChanged(nameof(HasActiveFilters));
        OnPropertyChanged(nameof(HasSelectedKitDetails));
        OnPropertyChanged(nameof(HasNoSelectedKitDetails));
    }

    partial void OnIncludeTrashedChanged(bool value)
    {
        if (!value && SelectedStatusFilter?.Status == KitStatus.Trashed)
            SelectedStatusFilter = null;
        RequestRefresh();
    }

    partial void OnSearchTextChanged(string? value)
    {
        RequestRefresh();
    }

    partial void OnSelectedManufacturerFilterChanged(LookupItemDto? value)
    {
        RequestRefresh();
    }

    partial void OnSelectedStatusFilterChanged(KitStatusLookupItemDto? value)
    {
        if (value?.Status == KitStatus.Trashed) IncludeTrashed = true;
        RequestRefresh();
    }

    partial void OnSelectedScaleFilterChanged(LookupItemDto? value)
    {
        RequestRefresh();
    }

    partial void OnSelectedKitKindFilterChanged(LookupItemDto? value)
    {
        RequestRefresh();
    }

    partial void OnSelectedSellerFilterChanged(LookupItemDto? value)
    {
        RequestRefresh();
    }

    partial void OnSelectedExternalLinkFilterChanged(ExternalLinkFilterOption? value)
    {
        RequestRefresh();
    }

    partial void OnSelectedSortOptionChanged(ModelKitSortOption? value)
    {
        RequestRefresh();
    }

    partial void OnSortDescendingChanged(bool value)
    {
        RequestRefresh();
    }

    partial void OnSelectedKitChanged(KitListItemViewModel? value)
    {
        if (_suppressSelectedKitDetailsLoad)
        {
            return;
        }

        if (value is null)
        {
            _detailsLoadVersion++;
            _isLoadingDetails = false;
            SelectedKitDetails = null;
            UpdateBusyState();
            return;
        }

        SelectedKitDetails = null;
        _ = LoadKitDetailsAsync(value, CancellationToken.None);
    }

    partial void OnSelectedKitDetailsChanged(KitDetailsSummaryViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelectedKitDetails));
        OnPropertyChanged(nameof(HasNoSelectedKitDetails));
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnSummaryChanged();
    }

    private void OnLocalCurrencyChanged(object? sender, LocalCurrencyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(LocalCurrencyColumnHeader));
        OnPropertyChanged(nameof(LocalCurrencyDetailsLabel));
        SelectedKitDetails?.NotifyLocalCurrencyChanged();
    }

    private void UpdateBusyState() => IsBusy = _isRefreshing || _isLoadingDetails || _isMutating;

    private void UpdateActiveFilters()
    {
        ActiveFilters.Clear();
        void Add(string label, Action remove) => ActiveFilters.Add(new(label, new RelayCommand(remove)));
        if (!string.IsNullOrWhiteSpace(SearchText)) Add($"Search: {SearchText.Trim()}", () => SearchText = null);
        if (SelectedManufacturerFilter is { } manufacturer) Add($"Manufacturer: {manufacturer.DisplayName}", () => SelectedManufacturerFilter = null);
        if (SelectedStatusFilter is { } status) Add($"Status: {status.DisplayName}", () => SelectedStatusFilter = null);
        if (SelectedScaleFilter is { } scale) Add($"Scale: {scale.DisplayName}", () => SelectedScaleFilter = null);
        if (SelectedKitKindFilter is { } kind) Add($"Kind: {kind.DisplayName}", () => SelectedKitKindFilter = null);
        if (SelectedSellerFilter is { } seller) Add($"Seller: {seller.DisplayName}", () => SelectedSellerFilter = null);
        if (SelectedExternalLinkFilter?.HasExternalUrl is not null) Add(SelectedExternalLinkFilter.DisplayName, () => SelectedExternalLinkFilter = ExternalLinkFilters[0]);
        if (IncludeTrashed) Add("Including trash", () => IncludeTrashed = false);
        OnSummaryChanged();
    }
}

public sealed record KitFilterIndicator(string Label, IRelayCommand RemoveCommand);

public sealed record ModelKitSortOption(string DisplayName, ModelKitSortField Field);

public sealed record ExternalLinkFilterOption(string DisplayName, bool? HasExternalUrl);

public sealed class KitDetailsSummaryViewModel : ObservableObject
{
    private const string EmptyValue = "-";
    private readonly CurrencyOptions _currencyOptions;

    public KitDetailsSummaryViewModel(ModelKitDetailsDto kit, CurrencyOptions options)
    {
        _currencyOptions = options;
        CurrencyOptionsValidator.ValidateAndNormalize(options);

        Id = kit.Id;
        Name = kit.Name;
        Manufacturer = ToDisplayValue(kit.Manufacturer);
        ManufacturerCode = ToDisplayValue(kit.ManufacturerCode);
        Scale = ToDisplayValue(kit.Scale);
        KitKind = ToDisplayValue(kit.KitKind);
        Status = kit.StatusDisplayName;
        BoughtDate = kit.BoughtDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? EmptyValue;
        Seller = ToDisplayValue(kit.Seller);
        OriginalCost = FormatOriginalCost(kit.OriginalCostAmount, kit.OriginalCostCurrency);
        CostUsd = FormatAmount(kit.CostUsd);
        CostEur = FormatAmount(kit.CostEur);
        CostLocal = FormatAmount(kit.CostLocal);
        LocalCurrencyLabel = string.IsNullOrWhiteSpace(kit.LocalCurrencyCode)
            ? "Currency unspecified" : kit.LocalCurrencyCode;
        ExchangeRateUpdatedAt = kit.ExchangeRateUpdatedAt?.ToString("yyyy-MM-dd", CultureInfo.CurrentCulture) ?? EmptyValue;
        ExternalUrl = kit.ExternalUrl;
        HasExternalUrl = !string.IsNullOrWhiteSpace(kit.ExternalUrl);
        Notes = kit.Notes;
        UpdatedAt = kit.UpdatedAt.ToString("g", CultureInfo.CurrentCulture);
    }

    public int Id { get; }

    public string Name { get; }

    public string Manufacturer { get; }

    public string ManufacturerCode { get; }

    public string Scale { get; }

    public string KitKind { get; }

    public string Status { get; }

    public string BoughtDate { get; }

    public string Seller { get; }

    public string OriginalCost { get; }

    public string CostUsd { get; }

    public string CostEur { get; }

    public string CostLocal { get; }

    public string LocalCurrencyLabel { get; }

    public string ExchangeRateUpdatedAt { get; }

    public string? ExternalUrl { get; }

    public bool HasExternalUrl { get; }

    public string? Notes { get; }

    public string UpdatedAt { get; }

    public void NotifyLocalCurrencyChanged()
    {
        OnPropertyChanged(nameof(LocalCurrencyLabel));
    }

    private static string ToDisplayValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? EmptyValue : value;
    }

    private static string FormatOriginalCost(decimal? amount, CurrencyCode? currency)
    {
        if (!amount.HasValue)
        {
            return EmptyValue;
        }

        var formattedAmount = FormatAmount(amount);

        return currency.HasValue
            ? $"{formattedAmount} {currency.Value}"
            : formattedAmount;
    }

    private static string FormatAmount(decimal? amount)
    {
        return amount.HasValue
            ? amount.Value.ToString("0.00", CultureInfo.CurrentCulture)
            : EmptyValue;
    }
}
