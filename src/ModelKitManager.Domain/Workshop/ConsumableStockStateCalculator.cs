using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Domain.Workshop;

public static class ConsumableStockStateCalculator
{
    public static ConsumableStockState Calculate(Consumable consumable)
    {
        ArgumentNullException.ThrowIfNull(consumable);

        return consumable.TrackingMode switch
        {
            ConsumableTrackingMode.NotTracked => ConsumableStockState.NotTracked,
            ConsumableTrackingMode.ApproximateLevel => CalculateApproximate(consumable.ApproximateLevel),
            ConsumableTrackingMode.ExactQuantity => CalculateExact(
                consumable.CurrentQuantity,
                consumable.MinimumQuantity),
            _ => ConsumableStockState.Unknown
        };
    }

    private static ConsumableStockState CalculateApproximate(
        ConsumableApproximateLevel? level)
    {
        return level switch
        {
            ConsumableApproximateLevel.Empty => ConsumableStockState.Empty,
            ConsumableApproximateLevel.Low => ConsumableStockState.Low,
            ConsumableApproximateLevel.Full
                or ConsumableApproximateLevel.High
                or ConsumableApproximateLevel.Half => ConsumableStockState.InStock,
            _ => ConsumableStockState.Unknown
        };
    }

    private static ConsumableStockState CalculateExact(
        decimal? currentQuantity,
        decimal? minimumQuantity)
    {
        if (!currentQuantity.HasValue)
        {
            return ConsumableStockState.Unknown;
        }

        if (currentQuantity.Value <= 0)
        {
            return ConsumableStockState.Empty;
        }

        return minimumQuantity.HasValue && currentQuantity.Value <= minimumQuantity.Value
            ? ConsumableStockState.Low
            : ConsumableStockState.InStock;
    }
}
