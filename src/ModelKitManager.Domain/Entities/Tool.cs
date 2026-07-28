using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Domain.Entities;

public sealed class Tool
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int? ManufacturerId { get; set; }

    public Manufacturer? Manufacturer { get; set; }

    public string? ProductCode { get; set; }

    public int ToolCategoryId { get; set; }

    public ToolCategory? ToolCategory { get; set; }

    public string? Description { get; set; }

    public int Quantity { get; set; } = 1;

    public ToolStatus Status { get; set; } = ToolStatus.Available;

    public ToolCondition Condition { get; set; } = ToolCondition.Good;

    public int? StorageLocationId { get; set; }

    public StorageLocation? StorageLocation { get; set; }

    public DateOnly? PurchaseDate { get; set; }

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

    public string? SerialNumber { get; set; }

    public DateOnly? WarrantyExpirationDate { get; set; }

    public bool IsFavorite { get; set; }

    public bool IsMaintenanceTrackingEnabled { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<ToolMaintenanceRecord> MaintenanceRecords { get; } =
        new List<ToolMaintenanceRecord>();

    public ICollection<ToolConsumable> ToolConsumables { get; } =
        new List<ToolConsumable>();
}
