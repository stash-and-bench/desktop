using ModelKitManager.Application.ModelKits;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

public sealed class ConsumableListQuery
{
    public string? SearchText { get; init; }

    public int? CategoryId { get; init; }

    public int? ManufacturerId { get; init; }

    public ConsumableTrackingMode? TrackingMode { get; init; }

    public ConsumableStockState? StockState { get; init; }

    public bool NeedsRestockOnly { get; init; }

    public int? StorageLocationId { get; init; }

    public ConsumableExpirationState? ExpirationState { get; init; }

    public ConsumableSortField SortBy { get; init; } = ConsumableSortField.Name;

    public SortDirection SortDirection { get; init; } = SortDirection.Ascending;
}
