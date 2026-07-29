using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.Scales;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class SummaryViewModel : PageViewModelBase
{
    private const string UnspecifiedLabel = "Unspecified";

    private readonly IUserDialogService _dialogs;
    private readonly IModelKitService _modelKitService;
    private readonly IWorkshopReportingService _workshopReporting;
    private readonly CurrencyOptions _currencyOptions;
    private readonly ILocalCurrencySettingsService _localCurrencySettings;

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
    private string totalUsdText = FormatAmount(0m);
    private string totalEurText = FormatAmount(0m);
    private string totalLocalText;
    private string refreshedAtText = "Not loaded";

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string statusText = "Ready";

    public SummaryViewModel(
        IModelKitService modelKitService,
        IWorkshopReportingService workshopReporting,
        IUserDialogService dialogs,
        CurrencyOptions currencyOptions,
        ILocalCurrencySettingsService localCurrencySettings)
        : base("Summary", "Collection statistics and cost totals")
    {
        _modelKitService = modelKitService;
        _workshopReporting = workshopReporting;
        _dialogs = dialogs;
        _currencyOptions = currencyOptions;
        _localCurrencySettings = localCurrencySettings;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
        _localCurrencySettings.LocalCurrencyChanged += OnLocalCurrencyChanged;

        totalLocalText = FormatAmount(0m);
    }

    public ObservableCollection<SummaryBreakdownItemViewModel> StatusBreakdown { get; } = new();

    public ObservableCollection<SummaryBreakdownItemViewModel> KitKindBreakdown { get; } = new();

    public ObservableCollection<SummaryBreakdownItemViewModel> ScaleBreakdown { get; } = new();

    public ObservableCollection<OriginalCostTotalViewModel> OriginalCostTotals { get; } = new();

    public event EventHandler<WorkshopSummaryNavigationTarget>?
        OpenWorkshopViewRequested;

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

    public string TotalLocalText
    {
        get => totalLocalText;
        private set => SetProperty(ref totalLocalText, value);
    }

    public string RefreshedAtText
    {
        get => refreshedAtText;
        private set => SetProperty(ref refreshedAtText, value);
    }

    public string LocalCurrencyLabel => _currencyOptions.LocalCurrency;

    public bool HasKits => TotalKits > 0;

    public bool HasNoKits => TotalKits == 0 && !IsBusy;

    public bool HasOriginalCostTotals => OriginalCostTotals.Count > 0;

    public bool HasNoOriginalCostTotals => OriginalCostTotals.Count == 0;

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
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        StatusText = "Loading summary";

        try
        {
            var kitsTask = _modelKitService.ListAsync(
                new ModelKitListQuery { IncludeTrashed = false },
                cancellationToken);
            var workshopSummaryTask =
                _workshopReporting.GetSummaryAsync(cancellationToken);
            await Task.WhenAll(kitsTask, workshopSummaryTask);

            ApplySummary(await kitsTask);
            ApplyWorkshopSummary(await workshopSummaryTask);
            RefreshedAtText = $"Updated {DateTimeOffset.Now.ToString("g", CultureInfo.CurrentCulture)}";
            StatusText = "Ready";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Summary refresh canceled";
        }
        catch (Exception ex)
        {
            StatusText = "Failed to load summary";
            await _dialogs.ShowErrorAsync(
                "Failed to load summary",
                "The collection and Workshop summary could not be loaded.",
                ex);
        }
        finally
        {
            IsBusy = false;
            NotifyAvailabilityChanged();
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

    private void ApplySummary(IReadOnlyCollection<ModelKitListItemDto> kits)
    {
        TotalKits = kits.Count;
        OwnedCount = kits.Count(kit => kit.Status == KitStatus.Owned);
        InProgressCount = kits.Count(kit => kit.Status is KitStatus.Started or KitStatus.OnHold);
        CompletedCount = kits.Count(kit => kit.Status == KitStatus.Completed);
        KitsWithRecordedCost = kits.Count(HasRecordedCost);
        KitsMissingCost = kits.Count - KitsWithRecordedCost;

        TotalUsdText = FormatAmount(kits.Sum(kit => kit.CostUsd ?? 0m));
        TotalEurText = FormatAmount(kits.Sum(kit => kit.CostEur ?? 0m));
        TotalLocalText = FormatAmount(kits.Sum(kit => kit.CostLocal ?? 0m));

        Replace(
            StatusBreakdown,
            kits.GroupBy(kit => new { kit.Status, kit.StatusDisplayName })
                .OrderBy(group => group.Key.Status)
                .Select(group => new SummaryBreakdownItemViewModel(group.Key.StatusDisplayName, group.Count(), kits.Count)));

        Replace(
            KitKindBreakdown,
            BuildNamedBreakdown(kits, kit => kit.KitKind));

        Replace(
            ScaleBreakdown,
            BuildScaleBreakdown(kits));

        Replace(
            OriginalCostTotals,
            kits.Where(kit => kit.OriginalCostAmount.HasValue)
                .GroupBy(kit => kit.OriginalCostCurrency?.Value ?? UnspecifiedLabel)
                .OrderBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(group => new OriginalCostTotalViewModel(
                    group.Key,
                    group.Sum(kit => kit.OriginalCostAmount ?? 0m),
                    group.Count())));

        NotifyAvailabilityChanged();
    }

    private static IEnumerable<SummaryBreakdownItemViewModel> BuildNamedBreakdown(
        IReadOnlyCollection<ModelKitListItemDto> kits,
        Func<ModelKitListItemDto, string?> labelSelector)
    {
        return kits.GroupBy(kit => ToBreakdownLabel(labelSelector(kit)))
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(group => new SummaryBreakdownItemViewModel(group.Key, group.Count(), kits.Count));
    }

    private static IEnumerable<SummaryBreakdownItemViewModel> BuildScaleBreakdown(
        IReadOnlyCollection<ModelKitListItemDto> kits)
    {
        return kits.GroupBy(kit => kit.Scale)
            .OrderBy(group => group.Key, ModelScaleComparer.Instance)
            .Select(group => new SummaryBreakdownItemViewModel(
                ToBreakdownLabel(group.Key),
                group.Count(),
                kits.Count));
    }

    private static bool HasRecordedCost(ModelKitListItemDto kit)
    {
        return kit.OriginalCostAmount.HasValue
            || kit.CostUsd.HasValue
            || kit.CostEur.HasValue
            || kit.CostLocal.HasValue;
    }

    private static string ToBreakdownLabel(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? UnspecifiedLabel : value;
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

    private static string FormatAmount(decimal amount)
    {
        return amount.ToString("N2", CultureInfo.CurrentCulture);
    }

    private void NotifyAvailabilityChanged()
    {
        OnPropertyChanged(nameof(HasKits));
        OnPropertyChanged(nameof(HasNoKits));
        OnPropertyChanged(nameof(HasOriginalCostTotals));
        OnPropertyChanged(nameof(HasNoOriginalCostTotals));
    }

    partial void OnIsBusyChanged(bool value)
    {
        RefreshCommand.NotifyCanExecuteChanged();
        NotifyAvailabilityChanged();
    }

    private void OnLocalCurrencyChanged(object? sender, LocalCurrencyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(LocalCurrencyLabel));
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
    public SummaryBreakdownItemViewModel(string label, int count, int totalCount)
    {
        Label = label;
        Count = count;
        CountText = count.ToString("N0", CultureInfo.CurrentCulture);
        Share = totalCount == 0 ? 0d : count * 100d / totalCount;
        ShareText = $"{Share.ToString("0.#", CultureInfo.CurrentCulture)}%";
    }

    public string Label { get; }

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
