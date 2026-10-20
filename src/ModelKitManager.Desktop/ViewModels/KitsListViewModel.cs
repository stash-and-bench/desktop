using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class KitsListViewModel : PageViewModelBase
{
    private readonly IUserDialogService _dialogs;
    private readonly IExternalLinkService _externalLinks;
    private readonly CurrencyOptions _currencyOptions;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;
    private readonly IKitLookupService _lookups;
    private readonly IModelKitService _modelKitService;
    private CancellationTokenSource? _refreshDebounce;
    private bool _isInitialized;
    private bool _suppressRefresh;
    private bool _suppressSelectedKitDetailsLoad;
    private int _detailsLoadVersion;
    private long _lookupLoadVersion;
    private long _refreshVersion;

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
        CurrencyOptions currencyOptions,
        ILocalCurrencySettingsService localCurrencySettings)
        : base("Kits", "Collection overview")
    {
        _modelKitService = modelKitService;
        _lookups = lookups;
        _dialogs = dialogs;
        _externalLinks = externalLinks;
        _currencyOptions = currencyOptions;
        _localCurrencySettings = localCurrencySettings;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
        _localCurrencySettings.LocalCurrencyChanged += OnLocalCurrencyChanged;

        foreach (var status in _lookups.ListKitStatuses())
        {
            Statuses.Add(status);
        }

        SortOptions.Add(new ModelKitSortOption("Name", ModelKitSortField.Name));
        SortOptions.Add(new ModelKitSortOption("Manufacturer", ModelKitSortField.Manufacturer));
        SortOptions.Add(new ModelKitSortOption("Status", ModelKitSortField.Status));
        SortOptions.Add(new ModelKitSortOption("Bought date", ModelKitSortField.BoughtDate));
        SortOptions.Add(new ModelKitSortOption("Seller", ModelKitSortField.Seller));
        SortOptions.Add(new ModelKitSortOption("Cost", ModelKitSortField.Cost));
        SelectedSortOption = SortOptions[0];

        ExternalLinkFilters.Add(new ExternalLinkFilterOption("Any link state", null));
        ExternalLinkFilters.Add(new ExternalLinkFilterOption("With external link", true));
        ExternalLinkFilters.Add(new ExternalLinkFilterOption("Without external link", false));
        SelectedExternalLinkFilter = ExternalLinkFilters[0];
    }

    public event EventHandler? NewKitRequested;

    public event EventHandler<int>? EditKitRequested;

    public ObservableCollection<KitListItemViewModel> Kits { get; } = new();

    public ObservableCollection<LookupItemDto> Manufacturers { get; } = new();

    public ObservableCollection<LookupItemDto> Scales { get; } = new();

    public ObservableCollection<LookupItemDto> Sellers { get; } = new();

    public ObservableCollection<LookupItemDto> KitKinds { get; } = new();

    public ObservableCollection<KitStatusLookupItemDto> Statuses { get; } = new();

    public ObservableCollection<ModelKitSortOption> SortOptions { get; } = new();

    public ObservableCollection<ExternalLinkFilterOption> ExternalLinkFilters { get; } = new();

    public string SummaryText => $"{Kits.Count} kits shown";

    public string FilterSummaryText => HasActiveFilters ? "Filtered collection" : "All active kits";

    public int TotalKits => Kits.Count;

    public int InProgressCount { get; private set; }

    public int CompletedCount { get; private set; }

    public bool HasKits => Kits.Count > 0;

    public bool HasNoKits => Kits.Count == 0 && !IsBusy;

    public bool HasSelectedKitDetails => SelectedKitDetails is not null;

    public bool HasNoSelectedKitDetails => SelectedKitDetails is null;

    public string LocalCurrencyColumnHeader => "Local cost";

    public string LocalCurrencyDetailsLabel => "Local cost";

    private bool HasActiveFilters =>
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

        IsBusy = true;
        StatusText = "Loading kits";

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
        _refreshDebounce?.Cancel();
        if (!_isInitialized)
        {
            await InitializeAsync(cancellationToken);
            return;
        }

        if (!await LoadLookupsAsync(cancellationToken)) return;
        await RefreshCoreAsync(cancellationToken);
    }

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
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

        IsBusy = true;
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
            await _dialogs.ShowErrorAsync("Failed to load kit", ex.Message);
        }
        finally
        {
            if (detailsLoadVersion == _detailsLoadVersion)
            {
                IsBusy = false;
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
        if (kit is null)
        {
            return;
        }

        var confirmed = await _dialogs.ConfirmAsync(
            "Move kit to trash",
            $"Move \"{kit.Name}\" to trashed kits? You can show trashed kits from the filter bar.",
            "Move to trash");

        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        StatusText = $"Moving {kit.Name} to trash";

        try
        {
            var result = await _modelKitService.DeleteAsync(kit.Id, cancellationToken);
            if (!result.Succeeded)
            {
                StatusText = "Kit was not found";
                await _dialogs.ShowErrorAsync("Could not move kit", "The selected kit no longer exists.");
                return;
            }

            SelectedKitDetails = null;
            await RefreshCoreAsync(cancellationToken);
            StatusText = "Kit moved to trash";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            StatusText = "Failed to move kit";
            await _dialogs.ShowErrorAsync("Could not move kit", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task OpenExternalLinkAsync(KitListItemViewModel? kit)
    {
        if (kit is null || string.IsNullOrWhiteSpace(kit.ExternalUrl))
        {
            return;
        }

        var opened = await _externalLinks.OpenAsync(kit.ExternalUrl);
        if (!opened)
        {
            StatusText = "Could not open external link";
            await _dialogs.ShowErrorAsync("Could not open link", "The external link is missing or is not a valid HTTP/HTTPS URL.");
            return;
        }

        StatusText = "External link opened";
    }

    [RelayCommand]
    private void ClearFilters()
    {
        _suppressRefresh = true;

        SearchText = null;
        SelectedManufacturerFilter = null;
        SelectedStatusFilter = null;
        SelectedScaleFilter = null;
        SelectedKitKindFilter = null;
        SelectedSellerFilter = null;
        SelectedExternalLinkFilter = ExternalLinkFilters.FirstOrDefault();
        IncludeTrashed = false;
        SortDescending = false;
        SelectedSortOption = SortOptions.FirstOrDefault();

        _suppressRefresh = false;
        RequestRefresh();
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
            SelectedScaleFilter = LookupChoices.Replace(Scales, scales, SelectedScaleFilter, false, scales: true);
            SelectedSellerFilter = LookupChoices.Replace(Sellers, sellers, SelectedSellerFilter, false);
            SelectedKitKindFilter = LookupChoices.Replace(KitKinds, kinds, SelectedKitKindFilter, false);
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
        StatusText = "Loading kits";

        try
        {
            var kits = await _modelKitService.ListAsync(
                new ModelKitListQuery
                {
                    SearchText = SearchText,
                    ManufacturerId = SelectedManufacturerFilter?.Id,
                    Status = SelectedStatusFilter?.Status,
                    ScaleId = SelectedScaleFilter?.Id,
                    KitKindId = SelectedKitKindFilter?.Id,
                    SellerId = SelectedSellerFilter?.Id,
                    HasExternalUrl = SelectedExternalLinkFilter?.HasExternalUrl,
                    IncludeTrashed = IncludeTrashed,
                    SortBy = SelectedSortOption?.Field ?? ModelKitSortField.Name,
                    SortDirection = SortDescending ? SortDirection.Descending : SortDirection.Ascending
                },
                cancellationToken);

            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            Kits.Clear();

            foreach (var kit in kits)
            {
                Kits.Add(new KitListItemViewModel(kit));
            }

            InProgressCount = kits.Count(kit => kit.Status is KitStatus.Started or KitStatus.OnHold);
            CompletedCount = kits.Count(kit => kit.Status == KitStatus.Completed);
            StatusText = "Ready";
            OnSummaryChanged();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (version != _refreshVersion || cancellationToken.IsCancellationRequested) return;
            StatusText = "Failed to load kits";
            await _dialogs.ShowErrorAsync("Failed to load kits", ex.Message);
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

        _refreshDebounce?.Cancel();
        _refreshDebounce = new CancellationTokenSource();
        _ = RefreshAfterDelayAsync(_refreshDebounce.Token);
    }

    private async Task RefreshAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(250, cancellationToken);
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
        OnPropertyChanged(nameof(HasSelectedKitDetails));
        OnPropertyChanged(nameof(HasNoSelectedKitDetails));
    }

    partial void OnIncludeTrashedChanged(bool value)
    {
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
            SelectedKitDetails = null;
            StatusText = "Ready";
            IsBusy = false;
            return;
        }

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

    private static LookupItemDto? FindById(
        IEnumerable<LookupItemDto> lookups,
        int? id)
    {
        return id.HasValue
            ? lookups.FirstOrDefault(lookup => lookup.Id == id.Value)
            : null;
    }
}

public sealed record ModelKitSortOption(string DisplayName, ModelKitSortField Field);

public sealed record ExternalLinkFilterOption(string DisplayName, bool? HasExternalUrl);

public sealed class KitDetailsSummaryViewModel : ObservableObject
{
    private const string EmptyValue = "-";
    private readonly CurrencyOptions _currencyOptions;

    public KitDetailsSummaryViewModel(ModelKitDetailsDto kit, CurrencyOptions currencyOptions)
    {
        _currencyOptions = currencyOptions;
        CurrencyOptionsValidator.ValidateAndNormalize(currencyOptions);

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
