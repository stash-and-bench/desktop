using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;

namespace StashAndBench.Desktop.ViewModels;

public enum InventoryScope { All, Tools, Materials }

public readonly record struct InventoryKey(InventoryScope Kind, int Id);

public sealed record InventoryRow(
    InventoryKey Key, string Name, string Category, string Manufacturer, string ProductCode,
    string Storage, DateOnly? PurchaseDate, string Status, string Amount,
    ToolListItemViewModel? Tool, ConsumableListItemViewModel? Material)
{
    public string Kind => Tool is null ? "Material" : "Tool";

    internal static InventoryRow From(ToolListItemDto value)
    {
        var tool = new ToolListItemViewModel(value);
        return new(new(InventoryScope.Tools, value.Id), tool.Name, tool.Category, tool.Manufacturer,
            tool.ProductCode, tool.StorageLocation, value.PurchaseDate, tool.Status,
            tool.Quantity.ToString(), tool, null);
    }

    internal static InventoryRow From(ConsumableListItemDto value)
    {
        var material = new ConsumableListItemViewModel(value);
        return new(new(InventoryScope.Materials, value.Id), material.Name, material.Category,
            material.Manufacturer, material.ProductCode, material.StorageLocation, value.PurchaseDate,
            material.StockState, material.CurrentStock, null, material);
    }
}

/// <summary>One entry point. Specialized scopes retain their own filters and sort choices.</summary>
public sealed partial class InventoryViewModel : PageViewModelBase
{
    private readonly IWorkshopService _store;
    private readonly IKitLookupService _lookups;
    private readonly IWorkshopLookupService _workshopLookups;
    private readonly IUserDialogService _dialogs;
    private readonly TimeProvider _timeProvider;
    private CancellationTokenSource? _debounce;
    private long _version;
    private long _selectionVersion;
    private bool _publishing;
    private bool _active;
    private InventoryKey? _outside;

    public InventoryViewModel(ToolsListViewModel tools, ConsumablesListViewModel materials,
        IWorkshopService store, IKitLookupService lookups, IWorkshopLookupService workshopLookups,
        IUserDialogService dialogs, TimeProvider timeProvider) : base("Inventory", "Workshop tools and materials")
    {
        Tools = tools;
        Materials = materials;
        _store = store;
        _lookups = lookups;
        _workshopLookups = workshopLookups;
        _dialogs = dialogs;
        _timeProvider = timeProvider;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLinking), nameof(CanBrowse))]
    private ToolConsumableRelationshipEditViewModel? linkEditor;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanBrowse))]
    private bool isOpeningLink;

    public bool IsLinking => LinkEditor is not null;
    public bool CanBrowse => !IsLinking && !IsOpeningLink;

    public ToolsListViewModel Tools { get; }
    public ConsumablesListViewModel Materials { get; }
    public ObservableCollection<LookupItemDto> Manufacturers { get; } = [];
    public ObservableCollection<WorkshopLookupValueDto> Locations { get; } = [];
    public string[] SortOptions { get; } = ["Name", "Category", "Manufacturer", "Purchase date"];
    public event EventHandler? AddRequested;
    public event EventHandler<InventoryScope>? ScopeRequested;
    public event EventHandler<WorkshopSummaryNavigationTarget>? PresetRequested;

    [RelayCommand]
    private void SwitchScope(InventoryScope scope) => ScopeRequested?.Invoke(this, scope);

    [RelayCommand]
    private void Preset(WorkshopSummaryNavigationTarget preset) => PresetRequested?.Invoke(this, preset);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAll), nameof(IsTools), nameof(IsMaterials))]
    private InventoryScope scope;
    public bool IsAll => Scope == InventoryScope.All;
    public bool IsTools => Scope == InventoryScope.Tools;
    public bool IsMaterials => Scope == InventoryScope.Materials;

    [ObservableProperty] private string? searchText;
    [ObservableProperty] private LookupItemDto? manufacturer;
    [ObservableProperty] private WorkshopLookupValueDto? location;
    [ObservableProperty] private string sortBy = "Name";
    [ObservableProperty] private bool descending;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string status = "";
    [ObservableProperty] private bool isDetailsOpen;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoRows))]
    private IReadOnlyList<InventoryRow> rows = [];
    public bool HasNoRows => Rows.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowTool), nameof(ShowMaterial), nameof(HasNoDetails))]
    private InventoryKey? displayed;
    public bool ShowTool => Displayed?.Kind == InventoryScope.Tools;
    public bool ShowMaterial => Displayed?.Kind == InventoryScope.Materials;
    public bool HasNoDetails => Displayed is null;
    public bool OutsideFilters => _outside.HasValue;

    private InventoryRow? _selected;
    public InventoryRow? Selected
    {
        get => _selected;
        set
        {
            if (_publishing || !SetProperty(ref _selected, value)) return;
            _ = DisplayAsync(value?.Key, false);
        }
    }

    [RelayCommand]
    private void Add() => AddRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void Edit(InventoryRow? row)
    {
        if (row?.Tool is { } tool) Tools.EditCommand.Execute(tool);
        if (row?.Material is { } material && Materials.EditCommand.CanExecute(material))
            Materials.EditCommand.Execute(material);
    }

    [RelayCommand]
    private async Task DeleteAsync(InventoryRow? row)
    {
        if (row?.Tool is { } tool) await Tools.DeleteCommand.ExecuteAsync(tool);
        if (row?.Material is { } material && Materials.DeleteCommand.CanExecute(material))
            await Materials.DeleteCommand.ExecuteAsync(material);
    }

    [RelayCommand]
    private async Task ViewDetailsAsync(InventoryRow? row)
    {
        if (row is null || !Rows.Contains(row)) return;
        SelectSilently(row);
        await DisplayAsync(row.Key, true);
    }

    private void SelectSilently(InventoryRow? row)
    {
        _publishing = true;
        try { SetProperty(ref _selected, row, nameof(Selected)); }
        finally { _publishing = false; }
    }

    public async Task<bool> OpenAsync(InventoryKey key)
    {
        if (!IsAll)
        {
            if (key.Kind == InventoryScope.Tools)
            {
                await Tools.OpenToolDetailsAsync(key.Id);
                return Tools.SelectedToolDetails?.Id == key.Id;
            }
            await Materials.OpenConsumableDetailsAsync(key.Id);
            return Materials.SelectedConsumableDetails?.Id == key.Id;
        }
        var previous = Displayed;
        var wasOpen = IsDetailsOpen;
        SelectSilently(Rows.FirstOrDefault(row => row.Key == key));
        var version = _selectionVersion + 1;
        if (await DisplayAsync(key, true)) return true;
        if (version == _selectionVersion && previous != key)
        {
            SelectSilently(Rows.FirstOrDefault(row => row.Key == previous));
            await DisplayAsync(previous, wasOpen);
        }
        return false;
    }

    private async Task<bool> DisplayAsync(InventoryKey? key, bool open)
    {
        var version = ++_selectionVersion;
        _outside = _selected is null ? key : null;
        OnPropertyChanged(nameof(OutsideFilters));
        Displayed = key;
        if (!key.HasValue) IsDetailsOpen = false;
        if (ShowTool)
        {
            await Materials.ShowInventoryDetailsAsync(null, default);
            await Tools.ShowInventoryDetailsAsync(key!.Value.Id, default);
        }
        else
        {
            await Tools.ShowInventoryDetailsAsync(null, default);
            await Materials.ShowInventoryDetailsAsync(key?.Id, default);
        }
        if (version != _selectionVersion || !IsAll || key is null) return false;
        if ((ShowTool ? Tools.SelectedToolDetails?.Id : Materials.SelectedConsumableDetails?.Id) != key.Value.Id)
            return false;
        if (open) IsDetailsOpen = true;
        return true;
    }

    internal void Deactivate()
    {
        _active = false;
        ++_version;
        ++_selectionVersion;
        _debounce?.Cancel();
        IsBusy = false;
        Tools.RefreshInventory = null;
        Materials.RefreshInventory = null;
    }

    internal void ShowSpecializedScope(InventoryScope next)
    {
        Deactivate();
        Scope = next;
    }

    public async Task ActivateAsync(InventoryScope next, bool shareFilters = false, bool deferMixedDetails = false)
    {
        var previous = Scope;
        var key = previous switch
        {
            InventoryScope.Tools when Tools.SelectedToolDetails is { } tool => new InventoryKey(previous, tool.Id),
            InventoryScope.Materials when Materials.SelectedConsumableDetails is { } material => new InventoryKey(previous, material.Id),
            InventoryScope.All => Displayed,
            _ => null
        };
        var detailsOpen = IsTools ? Tools.IsDetailsOpen : IsMaterials ? Materials.IsDetailsOpen : IsDetailsOpen;
        var search = IsTools ? Tools.SearchText : IsMaterials ? Materials.SearchText : SearchText;
        var maker = IsTools ? Tools.SelectedManufacturerFilter : IsMaterials ? Materials.SelectedManufacturerFilter : Manufacturer;
        var place = IsTools ? Tools.SelectedStorageLocationFilter : IsMaterials ? Materials.SelectedStorageLocationFilter : Location;
        Deactivate();
        if (shareFilters)
        {
            if (next == InventoryScope.Tools) Tools.ApplySharedFilters(search, maker, place);
            else if (next == InventoryScope.Materials) Materials.ApplySharedFilters(search, maker, place);
            else
            {
                (SearchText, Manufacturer, Location) = (search, maker, place);
                if (previous != next)
                {
                    SelectSilently(null);
                    _outside = null;
                    IsDetailsOpen = detailsOpen;
                }
            }
        }
        Scope = next;
        _active = true;
        if (IsAll)
        {
            Tools.RefreshInventory = Materials.RefreshInventory = RefreshMixedAsync;
            await RefreshMixedAsync(default, shareFilters ? key : null, deferMixedDetails);
        }
        else if (IsTools) await Tools.ReloadAsync();
        else await Materials.ReloadAsync();

        if (!shareFilters || previous == next || Scope != next || key?.Kind != next) return;
        if (IsTools && Tools.Tools.Any(item => item.Id == key.Value.Id))
        {
            await Tools.OpenToolDetailsAsync(key.Value.Id);
            Tools.IsDetailsOpen = detailsOpen;
        }
        if (IsMaterials && Materials.Consumables.Any(item => item.Id == key.Value.Id))
        {
            await Materials.OpenConsumableDetailsAsync(key.Value.Id);
            Materials.IsDetailsOpen = detailsOpen;
        }
    }

    [RelayCommand]
    private Task RefreshAsync(CancellationToken token)
    {
        _debounce?.Cancel();
        return RefreshMixedAsync(token);
    }

    private Task RefreshMixedAsync(CancellationToken token) => RefreshMixedAsync(token, null);

    private async Task RefreshMixedAsync(CancellationToken token, InventoryKey? enteringSelection,
        bool deferDetails = false)
    {
        if (!_active || !IsAll) return;
        var version = ++_version;
        var text = SearchText;
        var maker = Manufacturer?.Id;
        var place = Location?.Id;
        IsBusy = true;
        Status = "Loading inventory…";
        try
        {
            var tools = _store.ListToolItemsAsync(new ToolListQuery
                { SearchText = text, ManufacturerId = maker, StorageLocationId = place }, token);
            var materials = _store.ListConsumableItemsAsync(new ConsumableListQuery
                { SearchText = text, ManufacturerId = maker, StorageLocationId = place }, token);
            var manufacturers = _lookups.ListManufacturersAsync(false, token);
            var locations = _workshopLookups.ListAsync(WorkshopLookupType.StorageLocation, false, token);
            await Task.WhenAll(tools, materials, manufacturers, locations);
            if (version != _version || token.IsCancellationRequested) return;
            var items = tools.Result.Select(InventoryRow.From).Concat(materials.Result.Select(InventoryRow.From));
            var rows = Sort(items).ToArray();
            var key = Selected?.Key ?? _outside ?? enteringSelection;
            var selected = rows.FirstOrDefault(r => r.Key == key);
            _publishing = true;
            try
            {
                Manufacturer = LookupChoices.Replace(Manufacturers, manufacturers.Result,
                    manufacturers.Result.FirstOrDefault(item => item.Id == maker), false);
                Locations.Clear();
                foreach (var location in locations.Result) Locations.Add(location);
                Location = Locations.FirstOrDefault(x => x.Id == place);
                Materials.ResetThumbnails();
                Rows = rows;
                _selected = selected;
                OnPropertyChanged(nameof(Selected));
            }
            finally { _publishing = false; }
            if (place != Location?.Id || maker != Manufacturer?.Id)
            {
                await RefreshMixedAsync(token, enteringSelection, deferDetails);
                return;
            }
            Status = string.Join(" · ", new[] { rows.Length == 1 ? "1 item" : $"{rows.Length} items",
                Manufacturer?.DisplayName, Location?.Name }.Where(value => !string.IsNullOrEmpty(value)));
            if (!deferDetails) await DisplayAsync(selected?.Key ?? _outside, false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (version != _version || token.IsCancellationRequested) return;
            Status = "Inventory could not be refreshed. Try Refresh again.";
            await _dialogs.ShowErrorAsync("Could not load inventory", "Try refreshing the inventory.", ex);
        }
        finally { if (version == _version) IsBusy = false; }
    }

    private IOrderedEnumerable<InventoryRow> Sort(IEnumerable<InventoryRow> rows)
    {
        IOrderedEnumerable<InventoryRow> ordered = SortBy switch
        {
            "Category" => Order(row => row.Category),
            "Manufacturer" => Order(row => row.Manufacturer),
            "Purchase date" => Descending ? rows.OrderByDescending(row => row.PurchaseDate) : rows.OrderBy(row => row.PurchaseDate),
            _ => Order(row => row.Name)
        };
        return ordered.ThenBy(row => row.Name, StringComparer.Ordinal).ThenBy(row => row.Key.Kind).ThenBy(row => row.Key.Id);

        IOrderedEnumerable<InventoryRow> Order(Func<InventoryRow, string> selector) => Descending
            ? rows.OrderByDescending(selector, StringComparer.CurrentCultureIgnoreCase)
            : rows.OrderBy(selector, StringComparer.CurrentCultureIgnoreCase);
    }

    [RelayCommand]
    private void Clear()
    {
        SearchText = null;
        Manufacturer = null;
        Location = null;
    }

    private void RequestRefresh()
    {
        if (!_active || !IsAll || _publishing) return;
        ++_version;
        _debounce?.Cancel();
        _debounce = new();
        _ = RefreshAfterDelayAsync(_debounce);
    }

    private async Task RefreshAfterDelayAsync(CancellationTokenSource source)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), _timeProvider, source.Token);
            await RefreshMixedAsync(source.Token);
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested) { }
        finally
        {
            if (_debounce == source) _debounce = null;
            source.Dispose();
        }
    }

    partial void OnSearchTextChanged(string? value) => RequestRefresh();
    partial void OnManufacturerChanged(LookupItemDto? value) => RequestRefresh();
    partial void OnLocationChanged(WorkshopLookupValueDto? value) => RequestRefresh();
    partial void OnSortByChanged(string value) => RequestRefresh();
    partial void OnDescendingChanged(bool value) => RequestRefresh();
}
