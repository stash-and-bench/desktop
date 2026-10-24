using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.Extensions;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class SummaryViewModel : PageViewModelBase
{
    private const string UnspecifiedLabel = "Unspecified";

    private readonly IUserDialogService _dialogs;
    private readonly IModelKitSummaryService _summaryService;
    private readonly IWorkshopReportingService _workshopReporting;
    private readonly TimeProvider _timeProvider;
    private long _loadVersion;

    private int totalKits;
    private int ownedCount;
    private int inProgressCount;
    private int completedCount;
    private int kitsWithRecordedCost;
    private int kitsMissingCost;
    private int activeToolCount;
    private int maintenanceDueToolCount;
    private int brokenToolCount;
    private int lowStockConsumableCount;
    private int outOfStockConsumableCount;
    private int expiredConsumableCount;
    private int expiringSoonConsumableCount;
    private string totalUsdText = "Not recorded";
    private string totalEurText = "Not recorded";
    private string refreshedAtText = "Not loaded";

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string statusText = "Ready";

    public SummaryViewModel(
        IModelKitSummaryService summaryService,
        IWorkshopReportingService workshopReporting,
        IUserDialogService dialogs,
        TimeProvider timeProvider)
        : base("Summary", "Collection statistics and cost totals")
    {
        _summaryService = summaryService;
        _workshopReporting = workshopReporting;
        _dialogs = dialogs;
        _timeProvider = timeProvider;
    }

    public ObservableCollection<SummaryBreakdownItemViewModel> StatusBreakdown { get; } = new();

    public ObservableCollection<SummaryBreakdownItemViewModel> KitKindBreakdown { get; } = new();

    public ObservableCollection<SummaryBreakdownItemViewModel> ScaleBreakdown { get; } = new();

    public ObservableCollection<OriginalCostTotalViewModel> OriginalCostTotals { get; } = new();

    public ObservableCollection<OriginalCostTotalViewModel> LocalCostTotals { get; } = new();

    public event EventHandler<WorkshopSummaryNavigationTarget>?
        OpenWorkshopViewRequested;

    public event EventHandler<ModelKitListQuery>? OpenKitViewRequested;

    [ObservableProperty]
    private string usdCoverageText = "Not loaded";

    [ObservableProperty]
    private string eurCoverageText = "Not loaded";

    public int TotalKits
    {
        get => totalKits;
        private set => SetProperty(ref totalKits, value);
    }

    public int OwnedCount
    {
        get => ownedCount;
        private set => SetProperty(ref ownedCount, value);
    }

    public int InProgressCount
    {
        get => inProgressCount;
        private set => SetProperty(ref inProgressCount, value);
    }

    public int CompletedCount
    {
        get => completedCount;
        private set => SetProperty(ref completedCount, value);
    }

    public int KitsWithRecordedCost
    {
        get => kitsWithRecordedCost;
        private set => SetProperty(ref kitsWithRecordedCost, value);
    }

    public int KitsMissingCost
    {
        get => kitsMissingCost;
        private set => SetProperty(ref kitsMissingCost, value);
    }

    public int ActiveToolCount
    {
        get => activeToolCount;
        private set => SetProperty(ref activeToolCount, value);
    }

    public int MaintenanceDueToolCount
    {
        get => maintenanceDueToolCount;
        private set => SetProperty(ref maintenanceDueToolCount, value);
    }

    public int BrokenToolCount
    {
        get => brokenToolCount;
        private set => SetProperty(ref brokenToolCount, value);
    }

    public int LowStockConsumableCount
    {
        get => lowStockConsumableCount;
        private set => SetProperty(ref lowStockConsumableCount, value);
    }

    public int OutOfStockConsumableCount
    {
        get => outOfStockConsumableCount;
        private set => SetProperty(ref outOfStockConsumableCount, value);
    }

    public int ExpiredConsumableCount
    {
        get => expiredConsumableCount;
        private set => SetProperty(ref expiredConsumableCount, value);
    }

    public int ExpiringSoonConsumableCount
    {
        get => expiringSoonConsumableCount;
        private set => SetProperty(ref expiringSoonConsumableCount, value);
    }

    public string TotalUsdText
    {
        get => totalUsdText;
        private set => SetProperty(ref totalUsdText, value);
    }

    public string TotalEurText
    {
        get => totalEurText;
        private set => SetProperty(ref totalEurText, value);
    }

    public string RefreshedAtText
    {
        get => refreshedAtText;
        private set => SetProperty(ref refreshedAtText, value);
    }

    public bool HasKits => TotalKits > 0;

    public bool HasNoKits => TotalKits == 0 && !IsBusy;

    public bool HasOriginalCostTotals => OriginalCostTotals.Count > 0;

    public bool HasNoOriginalCostTotals => OriginalCostTotals.Count == 0;

    public bool HasNoLocalCostTotals => LocalCostTotals.Count == 0;

    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        return LoadAsync(cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private Task RefreshAsync(CancellationToken cancellationToken)
    {
        return LoadAsync(cancellationToken);
    }

    private bool CanRefresh()
    {
        return !IsBusy;
    }

    [RelayCommand]
    private void OpenActiveTools()
    {
        RequestWorkshopView(WorkshopSummaryNavigationTarget.ActiveTools);
    }

    [RelayCommand]
    private void OpenMaintenanceDue()
    {
        RequestWorkshopView(WorkshopSummaryNavigationTarget.MaintenanceDue);
    }

    [RelayCommand]
    private void OpenBrokenTools()
    {
        RequestWorkshopView(WorkshopSummaryNavigationTarget.BrokenTools);
    }

    [RelayCommand]
    private void OpenLowStockConsumables()
    {
        RequestWorkshopView(
            WorkshopSummaryNavigationTarget.LowStockConsumables);
    }

    [RelayCommand]
    private void OpenOutOfStockConsumables()
    {
        RequestWorkshopView(
            WorkshopSummaryNavigationTarget.OutOfStockConsumables);
    }

    [RelayCommand]
    private void OpenExpiredConsumables()
    {
        RequestWorkshopView(
            WorkshopSummaryNavigationTarget.ExpiredConsumables);
    }

    [RelayCommand]
    private void OpenExpiringSoonConsumables()
    {
        RequestWorkshopView(
            WorkshopSummaryNavigationTarget.ExpiringSoonConsumables);
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var version = ++_loadVersion;
        IsBusy = true;
        StatusText = "Loading summary";

        try
        {
            var kitsTask = _summaryService.GetSummaryAsync(cancellationToken);
            var workshopSummaryTask =
                _workshopReporting.GetSummaryAsync(cancellationToken);
            await Task.WhenAll(kitsTask, workshopSummaryTask);

            if (version != _loadVersion || cancellationToken.IsCancellationRequested) return;

            ApplySummary(await kitsTask);
            ApplyWorkshopSummary(await workshopSummaryTask);
            RefreshedAtText = $"Updated {_timeProvider.GetLocalNow().ToString("g", CultureInfo.CurrentCulture)}";
            StatusText = "Ready";
        }
        catch (OperationCanceledException)
        {
            if (version == _loadVersion) StatusText = "Summary refresh canceled";
        }
        catch (Exception ex)
        {
            if (version != _loadVersion || cancellationToken.IsCancellationRequested) return;
            StatusText = "Failed to load summary";
            await _dialogs.ShowErrorAsync(
                "Failed to load summary",
                "The collection and Workshop summary could not be loaded.",
                ex);
        }
        finally
        {
            if (version == _loadVersion)
            {
                IsBusy = false;
                NotifyAvailabilityChanged();
            }
        }
    }

    private void ApplyWorkshopSummary(WorkshopSummaryDto summary)
    {
        ActiveToolCount = summary.ActiveToolCount;
        MaintenanceDueToolCount = summary.MaintenanceDueToolCount;
        BrokenToolCount = summary.BrokenToolCount;
        LowStockConsumableCount = summary.LowStockConsumableCount;
        OutOfStockConsumableCount = summary.OutOfStockConsumableCount;
        ExpiredConsumableCount = summary.ExpiredConsumableCount;
        ExpiringSoonConsumableCount = summary.ExpiringSoonConsumableCount;
    }

    private void RequestWorkshopView(WorkshopSummaryNavigationTarget target)
    {
        OpenWorkshopViewRequested?.Invoke(this, target);
    }

    private void ApplySummary(ModelKitSummaryDto summary)
    {
        TotalKits = summary.TotalKits;
        OwnedCount = summary.Statuses.Where(item => item.Status == KitStatus.Owned).Sum(item => item.Count);
        InProgressCount = summary.Statuses.Where(item => item.Status is KitStatus.Started or KitStatus.OnHold).Sum(item => item.Count);
        CompletedCount = summary.Statuses.Where(item => item.Status == KitStatus.Completed).Sum(item => item.Count);
        KitsWithRecordedCost = summary.KitsWithRecordedCost;
        KitsMissingCost = TotalKits - KitsWithRecordedCost;

        TotalUsdText = FormatAmount(summary.TotalUsd);
        TotalEurText = FormatAmount(summary.TotalEur);
        UsdCoverageText = Coverage(summary.UsdValuedKits, TotalKits);
        EurCoverageText = Coverage(summary.EurValuedKits, TotalKits);
        Replace(LocalCostTotals, summary.LocalCosts.Select(CostTotal));

        Replace(
            StatusBreakdown,
            summary.Statuses.Select(item => Breakdown(item.Status.ToDisplayName(), item.Count,
                new ModelKitListQuery { Status = item.Status })));

        Replace(
            KitKindBreakdown,
            summary.KitKinds.Select(item => Breakdown(ToBreakdownLabel(item), item.Count,
                new ModelKitListQuery { KitKindId = item.Id, OnlyWithoutKitKind = item.Id is null })));

        Replace(
            ScaleBreakdown,
            summary.Scales.Select(item => Breakdown(ToBreakdownLabel(item), item.Count,
                new ModelKitListQuery { ScaleId = item.Id, OnlyWithoutScale = item.Id is null })));

        Replace(
            OriginalCostTotals,
            summary.OriginalCosts.Select(CostTotal));

        NotifyAvailabilityChanged();
    }

    private SummaryBreakdownItemViewModel Breakdown(string label, int count, ModelKitListQuery query) =>
        new(label, count, TotalKits, new RelayCommand(() => OpenKitViewRequested?.Invoke(this, query)));

    private static OriginalCostTotalViewModel CostTotal(ModelKitCostTotal total) =>
        new(total.CurrencyCode, total.Amount, total.KitCount);

    private static string Coverage(int valued, int total) =>
        $"{valued:N0} of {total:N0} kits valued; {total - valued:N0} missing";

    private static string ToBreakdownLabel(ModelKitLookupCount item)
    {
        return item.Id is null ? UnspecifiedLabel
            : string.IsNullOrWhiteSpace(item.Name) ? "(empty name)" : item.Name;
    }

    private static void Replace<T>(
        ObservableCollection<T> target,
        IEnumerable<T> values)
    {
        target.Clear();

        foreach (var value in values)
        {
            target.Add(value);
        }
    }

    private static string FormatAmount(decimal? amount)
    {
        return amount?.ToString("N2", CultureInfo.CurrentCulture) ?? "Not recorded";
    }

    private void NotifyAvailabilityChanged()
    {
        OnPropertyChanged(nameof(HasKits));
        OnPropertyChanged(nameof(HasNoKits));
        OnPropertyChanged(nameof(HasOriginalCostTotals));
        OnPropertyChanged(nameof(HasNoOriginalCostTotals));
        OnPropertyChanged(nameof(HasNoLocalCostTotals));
    }

    partial void OnIsBusyChanged(bool value)
    {
        RefreshCommand.NotifyCanExecuteChanged();
        NotifyAvailabilityChanged();
    }
}

public enum WorkshopSummaryNavigationTarget
{
    ActiveTools = 0,
    MaintenanceDue = 1,
    BrokenTools = 2,
    LowStockConsumables = 3,
    OutOfStockConsumables = 4,
    ExpiredConsumables = 5,
    ExpiringSoonConsumables = 6
}

public sealed class SummaryBreakdownItemViewModel
{
    public SummaryBreakdownItemViewModel(string label, int count, int totalCount, IRelayCommand openCommand)
    {
        Label = label;
        Count = count;
        CountText = count.ToString("N0", CultureInfo.CurrentCulture);
        Share = totalCount == 0 ? 0d : count * 100d / totalCount;
        ShareText = $"{Share.ToString("0.#", CultureInfo.CurrentCulture)}%";
        OpenCommand = openCommand;
    }

    public string Label { get; }

    public IRelayCommand OpenCommand { get; }

    public int Count { get; }

    public string CountText { get; }

    public double Share { get; }

    public string ShareText { get; }
}

public sealed class OriginalCostTotalViewModel
{
    public OriginalCostTotalViewModel(string currencyCode, decimal amount, int kitCount)
    {
        CurrencyCode = currencyCode;
        AmountText = amount.ToString("N2", CultureInfo.CurrentCulture);
        KitCountText = kitCount == 1
            ? "1 kit"
            : $"{kitCount.ToString("N0", CultureInfo.CurrentCulture)} kits";
    }

    public string CurrencyCode { get; }

    public string AmountText { get; }

    public string KitCountText { get; }
}
