using ModelKitManager.Application.Export;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.Workshop;

namespace ModelKitManager.Application.Workshop;

internal sealed class WorkshopReportingService : IWorkshopReportingService
{
    private const int AttentionWindowDays = 30;

    private readonly IWorkshopReportingStore _store;
    private readonly TimeProvider _timeProvider;

    public WorkshopReportingService(
        IWorkshopReportingStore store,
        TimeProvider timeProvider)
    {
        _store = store;
        _timeProvider = timeProvider;
    }

    public async Task<WorkshopSummaryDto> GetSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        var snapshot = await _store.GetSummarySnapshotAsync(cancellationToken);
        var today = GetLocalToday();
        var attentionWindowEnd = today.AddDays(AttentionWindowDays);

        var stockStates = snapshot.Consumables
            .Select(CalculateStockState)
            .ToArray();
        var expirationStates = snapshot.Consumables
            .Select(consumable => ConsumableExpirationStateCalculator.Calculate(
                consumable.ExpirationDate,
                today,
                AttentionWindowDays))
            .ToArray();

        return new WorkshopSummaryDto
        {
            ActiveToolCount = snapshot.Tools.Count(tool =>
                tool.Status is not ToolStatus.Retired
                    and not ToolStatus.Sold
                    and not ToolStatus.Discarded),
            MaintenanceDueToolCount = snapshot.Tools.Count(tool =>
                tool.IsMaintenanceTrackingEnabled
                && tool.NextMaintenanceDate.HasValue
                && tool.NextMaintenanceDate.Value <= attentionWindowEnd),
            BrokenToolCount = snapshot.Tools.Count(tool =>
                tool.Status == ToolStatus.Broken),
            LowStockConsumableCount = stockStates.Count(state =>
                state == ConsumableStockState.LowStock),
            OutOfStockConsumableCount = stockStates.Count(state =>
                state == ConsumableStockState.OutOfStock),
            ExpiredConsumableCount = expirationStates.Count(state =>
                state == ConsumableExpirationState.Expired),
            ExpiringSoonConsumableCount = expirationStates.Count(state =>
                state == ConsumableExpirationState.ExpiringSoon)
        };
    }

    public async Task<WorkshopExportData> GetExportDataAsync(
        CancellationToken cancellationToken = default)
    {
        var data = await _store.GetExportDataAsync(cancellationToken);
        var today = GetLocalToday();

        foreach (var consumable in data.Consumables)
        {
            consumable.StockState = CalculateStockState(consumable);
            consumable.ExpirationState =
                ConsumableExpirationStateCalculator.Calculate(
                    consumable.ExpirationDate,
                    today,
                    AttentionWindowDays);
        }

        return data;
    }

    private DateOnly GetLocalToday()
    {
        return DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
    }

    private static ConsumableStockState CalculateStockState(
        WorkshopConsumableSummaryItem consumable)
    {
        return CalculateStockState(
            consumable.TrackingMode,
            consumable.CurrentQuantity,
            consumable.MinimumQuantity,
            consumable.ApproximateLevel);
    }

    private static ConsumableStockState CalculateStockState(
        ConsumableExportRow consumable)
    {
        return CalculateStockState(
            consumable.TrackingMode,
            consumable.CurrentQuantity,
            consumable.MinimumQuantity,
            consumable.ApproximateLevel);
    }

    private static ConsumableStockState CalculateStockState(
        ConsumableTrackingMode trackingMode,
        decimal? currentQuantity,
        decimal? minimumQuantity,
        ConsumableApproximateLevel? approximateLevel)
    {
        return ConsumableStockStateCalculator.Calculate(
            new Consumable
            {
                TrackingMode = trackingMode,
                CurrentQuantity = currentQuantity,
                MinimumQuantity = minimumQuantity,
                ApproximateLevel = approximateLevel
            });
    }
}
