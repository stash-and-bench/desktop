using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

public sealed record ConsumableRelationshipCandidateDto
{
    public ConsumableRelationshipCandidateDto(
        int id,
        string name,
        string? manufacturer,
        string? productCode,
        ConsumableTrackingMode trackingMode,
        decimal? currentQuantity,
        ConsumableQuantityUnit? quantityUnit,
        ConsumableApproximateLevel? approximateLevel,
        decimal? minimumQuantity,
        ConsumableStockState stockState,
        string? storageLocation)
    {
        Id = id;
        Name = name;
        Manufacturer = manufacturer;
        ProductCode = productCode;
        TrackingMode = trackingMode;
        CurrentQuantity = currentQuantity;
        QuantityUnit = quantityUnit;
        ApproximateLevel = approximateLevel;
        MinimumQuantity = minimumQuantity;
        StockState = stockState;
        StorageLocation = storageLocation;
    }

    public int Id { get; init; }

    public string Name { get; init; }

    public string? Manufacturer { get; init; }

    public string? ProductCode { get; init; }

    public ConsumableTrackingMode TrackingMode { get; init; }

    public decimal? CurrentQuantity { get; init; }

    public ConsumableQuantityUnit? QuantityUnit { get; init; }

    public ConsumableApproximateLevel? ApproximateLevel { get; init; }

    public decimal? MinimumQuantity { get; init; }

    public ConsumableStockState StockState { get; init; }

    public string? StorageLocation { get; init; }
}
