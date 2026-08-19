using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Domain.Entities;

public sealed class Consumable
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int? ManufacturerId { get; set; }

    public Manufacturer? Manufacturer { get; set; }

    public string? ProductCode { get; set; }

    public int ConsumableCategoryId { get; set; }

    public ConsumableCategory? ConsumableCategory { get; set; }

    public string? Description { get; set; }

    public ConsumableTrackingMode TrackingMode { get; set; } =
        ConsumableTrackingMode.NotTracked;

    public decimal? CurrentQuantity { get; set; }

    public ConsumableQuantityUnit? QuantityUnit { get; set; }

    public ConsumableApproximateLevel? ApproximateLevel { get; set; }

    public decimal? MinimumQuantity { get; set; }

    public decimal? TargetQuantity { get; set; }

    public decimal? PackageSize { get; set; }

    public int? StorageLocationId { get; set; }

    public StorageLocation? StorageLocation { get; set; }

    public int? SellerId { get; set; }

    public Seller? Seller { get; set; }

    public decimal? OriginalCostAmount { get; set; }

    public CurrencyCode? OriginalCostCurrency { get; set; }

    public decimal? CostUsd { get; set; }

    public decimal? CostEur { get; set; }

    public decimal? CostLocal { get; set; }

    public string? LocalCurrencyCode { get; set; }

    public DateTimeOffset? ExchangeRateUpdatedAt { get; set; }

    public string? ProductUrl { get; set; }

    public DateOnly? PurchaseDate { get; set; }

    public DateOnly? OpenedDate { get; set; }

    public DateOnly? ExpirationDate { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public ConsumablePhoto? Photo { get; set; }

    public ICollection<ToolConsumable> ToolConsumables { get; } =
        new List<ToolConsumable>();
}
