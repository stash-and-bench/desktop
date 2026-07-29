using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

public sealed class WorkshopSummarySnapshot
{
    public IReadOnlyList<WorkshopToolSummaryItem> Tools { get; init; } = [];

    public IReadOnlyList<WorkshopConsumableSummaryItem> Consumables { get; init; } = [];
}

public sealed class WorkshopToolSummaryItem
{
    public ToolStatus Status { get; init; }

    public bool IsMaintenanceTrackingEnabled { get; init; }

    public DateOnly? NextMaintenanceDate { get; init; }
}

public sealed class WorkshopConsumableSummaryItem
{
    public ConsumableTrackingMode TrackingMode { get; init; }

    public decimal? CurrentQuantity { get; init; }

    public decimal? MinimumQuantity { get; init; }

    public ConsumableApproximateLevel? ApproximateLevel { get; init; }

    public DateOnly? ExpirationDate { get; init; }
}
