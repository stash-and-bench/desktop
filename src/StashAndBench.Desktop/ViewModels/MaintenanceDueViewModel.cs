using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Workshop;
using StashAndBench.Desktop.Services;
using StashAndBench.Domain.Enums;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class MaintenanceDueViewModel : PageViewModelBase
{
    private readonly IWorkshopService _workshop;
    private readonly IWorkshopLookupService _workshopLookups;
    private readonly IUserDialogService _dialogs;
    private bool _isInitialized;
    private bool _suppressRefresh;
    private int _refreshVersion;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private MaintenanceStateOption? selectedStateFilter;

    [ObservableProperty]
    private WorkshopLookupValueDto? selectedCategoryFilter;

    [ObservableProperty]
    private MaintenanceTypeOption? selectedMaintenanceTypeFilter;

    [ObservableProperty]
    private string statusText = "Ready";

    public MaintenanceDueViewModel(
        IWorkshopService workshop,
        IWorkshopLookupService workshopLookups,
        IUserDialogService dialogs)
        : base("Maintenance Due", "Overdue, due today, and upcoming within 30 days")
    {
        _workshop = workshop;
        _workshopLookups = workshopLookups;
        _dialogs = dialogs;

        States.Add(
            new MaintenanceStateOption(
                ToolMaintenanceState.Overdue.ToDisplayName(),
                ToolMaintenanceState.Overdue));
        States.Add(
            new MaintenanceStateOption(
                ToolMaintenanceState.DueToday.ToDisplayName(),
                ToolMaintenanceState.DueToday));
        States.Add(
            new MaintenanceStateOption(
                ToolMaintenanceState.Upcoming.ToDisplayName(),
                ToolMaintenanceState.Upcoming));

        foreach (var maintenanceType in Enum.GetValues<MaintenanceType>())
        {
            MaintenanceTypes.Add(
                new MaintenanceTypeOption(
                    maintenanceType.ToDisplayName(),
                    maintenanceType));
        }
    }

    public event EventHandler<int>? OpenToolRequested;

    public event EventHandler<int>? AddMaintenanceRequested;

    public ObservableCollection<MaintenanceDueItemViewModel> Items { get; } = new();

    public ObservableCollection<MaintenanceStateOption> States { get; } = new();

    public ObservableCollection<WorkshopLookupValueDto> Categories { get; } = new();

    public ObservableCollection<MaintenanceTypeOption> MaintenanceTypes { get; } = new();

    public bool HasItems => Items.Count > 0;

    public bool HasNoItems => Items.Count == 0 && !IsBusy;

    public string SummaryText => Items.Count == 1
        ? "1 tool needs attention"
        : $"{Items.Count} tools need attention";

    public Task InitializeAsync(CancellationToken cancellationToken = default) =>
        RefreshCoreAsync(cancellationToken);

    public Task ReloadAsync(CancellationToken cancellationToken = default) =>
        InitializeAsync(cancellationToken);

    [RelayCommand]
    private Task RefreshAsync(CancellationToken cancellationToken) =>
        InitializeAsync(cancellationToken);

    [RelayCommand]
    private void OpenTool(MaintenanceDueItemViewModel? item)
    {
        if (item is not null)
        {
            OpenToolRequested?.Invoke(this, item.ToolId);
        }
    }

    [RelayCommand]
    private void AddMaintenance(MaintenanceDueItemViewModel? item)
    {
        if (item is not null)
        {
            AddMaintenanceRequested?.Invoke(this, item.ToolId);
        }
    }

    [RelayCommand]
    private Task ClearFiltersAsync() => ShowAllAsync();

    public Task ShowAllAsync()
    {
        _suppressRefresh = true;
        SelectedStateFilter = null;
        SelectedCategoryFilter = null;
        SelectedMaintenanceTypeFilter = null;
        _suppressRefresh = false;
        return ReloadAsync();
    }

    private void ReplaceCategories(IReadOnlyList<WorkshopLookupValueDto> categories)
    {
        // Capture at publication time: the user may change filters during the read.
        var selectedId = SelectedCategoryFilter?.Id;
        var previous = Categories.ToDictionary(category => category.Id);
        _suppressRefresh = true;
        try
        {
            Categories.Clear();
            foreach (var category in categories)
            {
                Categories.Add(previous.TryGetValue(category.Id, out var existing)
                    && existing == category ? existing : category);
            }

            // Inactive categories remain filterable; deleted categories clear the filter.
            SelectedCategoryFilter = Categories.FirstOrDefault(category => category.Id == selectedId);
        }
        finally
        {
            _suppressRefresh = false;
        }
    }

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        var refreshVersion = ++_refreshVersion;
        IsBusy = true;
        StatusText = "Loading maintenance schedule";

        try
        {
            var categories = await _workshopLookups.ListAsync(
                WorkshopLookupType.ToolCategory,
                activeOnly: false,
                cancellationToken);
            if (refreshVersion != _refreshVersion || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            ReplaceCategories(categories);
            _isInitialized = true;

            var items = await _workshop.ListMaintenanceDueAsync(
                new MaintenanceDueQuery
                {
                    MaintenanceState = SelectedStateFilter?.MaintenanceState,
                    CategoryId = SelectedCategoryFilter?.Id,
                    MaintenanceType =
                        SelectedMaintenanceTypeFilter?.MaintenanceType
                },
                cancellationToken);

            if (refreshVersion != _refreshVersion || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            Items.Clear();
            foreach (var item in items)
            {
                Items.Add(new MaintenanceDueItemViewModel(item));
            }

            StatusText = "Ready";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (refreshVersion != _refreshVersion)
            {
                return;
            }

            StatusText = "Could not load maintenance schedule";
            await _dialogs.ShowErrorAsync(
                "Could not load maintenance due",
                "The maintenance schedule could not be loaded.",
                ex);
        }
        finally
        {
            if (refreshVersion == _refreshVersion)
            {
                IsBusy = false;
                NotifySummaryChanged();
            }
        }
    }

    private void RequestRefresh()
    {
        if (_isInitialized && !_suppressRefresh)
        {
            _ = RefreshCoreAsync(CancellationToken.None);
        }
    }

    private void NotifySummaryChanged()
    {
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(HasNoItems));
        OnPropertyChanged(nameof(SummaryText));
    }

    partial void OnSelectedStateFilterChanged(MaintenanceStateOption? value) =>
        RequestRefresh();

    partial void OnSelectedCategoryFilterChanged(WorkshopLookupValueDto? value) =>
        RequestRefresh();

    partial void OnSelectedMaintenanceTypeFilterChanged(MaintenanceTypeOption? value) =>
        RequestRefresh();

    partial void OnIsBusyChanged(bool value) => NotifySummaryChanged();
}
