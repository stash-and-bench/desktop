using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

public sealed record ConsumableListItemDto(
    int Id,
    string Name,
    string Category,
    string? Manufacturer,
    string? ProductCode,
    ConsumableTrackingMode TrackingMode,
    decimal? CurrentQuantity,
    ConsumableQuantityUnit? QuantityUnit,
    ConsumableApproximateLevel? ApproximateLevel,
    decimal? MinimumQuantity,
    decimal? TargetQuantity,
    ConsumableStockState StockState,
    string? StorageLocation,
    DateOnly? ExpirationDate,
    ConsumableExpirationState ExpirationState,
    DateOnly? PurchaseDate,
    string? Seller,
    string? ProductUrl,
    bool HasPhoto);
