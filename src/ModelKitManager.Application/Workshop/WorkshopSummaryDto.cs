namespace ModelKitManager.Application.Workshop;

public sealed class WorkshopSummaryDto
{
    public int ActiveToolCount { get; init; }

    public int MaintenanceDueToolCount { get; init; }

    public int BrokenToolCount { get; init; }

    public int LowStockConsumableCount { get; init; }

    public int OutOfStockConsumableCount { get; init; }

    public int ExpiredConsumableCount { get; init; }

    public int ExpiringSoonConsumableCount { get; init; }
}
