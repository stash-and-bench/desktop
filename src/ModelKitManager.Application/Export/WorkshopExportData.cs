using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;

namespace ModelKitManager.Application.Export;

public sealed class WorkshopExportData
{
    public IReadOnlyList<ToolExportRow> Tools { get; init; } = [];

    public IReadOnlyList<ToolMaintenanceExportRow> MaintenanceRecords { get; init; } = [];

    public IReadOnlyList<ConsumableExportRow> Consumables { get; init; } = [];

    public IReadOnlyList<ToolConsumableExportRow> Relationships { get; init; } = [];

    public IReadOnlyList<WorkshopLookupExportRow> ToolCategories { get; init; } = [];

    public IReadOnlyList<WorkshopLookupExportRow> ConsumableCategories { get; init; } = [];

    public IReadOnlyList<WorkshopLookupExportRow> StorageLocations { get; init; } = [];
}

public sealed class ToolExportRow
{
    public decimal? CostUsd { get; init; }

    public decimal? CostEur { get; init; }

    public decimal? CostLocal { get; init; }

    public string? LocalCurrencyCode { get; init; }

    public DateTimeOffset? ExchangeRateUpdatedAt { get; init; }

    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    public string? Manufacturer { get; init; }

    public string? ProductCode { get; init; }

    public int Quantity { get; init; }

    public ToolStatus Status { get; init; }

    public ToolCondition Condition { get; init; }

    public string? StorageLocation { get; init; }

    public DateOnly? PurchaseDate { get; init; }

    public string? Seller { get; init; }

    public decimal? OriginalCostAmount { get; init; }

    public CurrencyCode? OriginalCostCurrency { get; init; }

    public string? ProductUrl { get; init; }

    public string? SerialNumber { get; init; }

    public DateOnly? WarrantyExpirationDate { get; init; }

    public bool IsMaintenanceTrackingEnabled { get; init; }

    public DateOnly? LastMaintenanceDate { get; init; }

    public DateOnly? NextMaintenanceDate { get; init; }

    public string? Notes { get; init; }

}

public sealed class ToolMaintenanceExportRow
{
    public decimal? CostUsd { get; init; }

    public decimal? CostEur { get; init; }

    public decimal? CostLocal { get; init; }

    public string? LocalCurrencyCode { get; init; }

    public DateTimeOffset? ExchangeRateUpdatedAt { get; init; }

    public int Id { get; init; }

    public int ToolId { get; init; }

    public string ToolName { get; init; } = string.Empty;

    public DateOnly MaintenanceDate { get; init; }

    public MaintenanceType MaintenanceType { get; init; }

    public string Description { get; init; } = string.Empty;

    public string? PartsReplaced { get; init; }

    public decimal? OriginalCostAmount { get; init; }

    public CurrencyCode? OriginalCostCurrency { get; init; }

    public string? PerformedBy { get; init; }

    public DateOnly? NextMaintenanceDate { get; init; }

    public string? Notes { get; init; }

}

public sealed class ConsumableExportRow
{
    public decimal? CostUsd { get; init; }

    public decimal? CostEur { get; init; }

    public decimal? CostLocal { get; init; }

    public string? LocalCurrencyCode { get; init; }

    public DateTimeOffset? ExchangeRateUpdatedAt { get; init; }

    public decimal? OriginalCostAmount { get; init; }

    public CurrencyCode? OriginalCostCurrency { get; init; }

    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    public string? Manufacturer { get; init; }

    public string? ProductCode { get; init; }

    public ConsumableTrackingMode TrackingMode { get; init; }

    public decimal? CurrentQuantity { get; init; }

    public ConsumableQuantityUnit? QuantityUnit { get; init; }

    public ConsumableApproximateLevel? ApproximateLevel { get; init; }

    public decimal? MinimumQuantity { get; init; }

    public decimal? TargetQuantity { get; init; }

    public ConsumableStockState StockState { get; set; }

    public decimal? PackageSize { get; init; }

    public string? StorageLocation { get; init; }

    public string? Seller { get; init; }

    public DateOnly? PurchaseDate { get; init; }

    public DateOnly? OpenedDate { get; init; }

    public DateOnly? ExpirationDate { get; init; }

    public ConsumableExpirationState ExpirationState { get; set; }

    public string? Notes { get; init; }

    public bool HasPhoto { get; init; }

    public string? PhotoContentType { get; init; }

    public int? PhotoWidth { get; init; }

    public int? PhotoHeight { get; init; }

    public int? PhotoSizeBytes { get; init; }
}

public sealed class ToolConsumableExportRow
{
    public int ToolId { get; init; }

    public string ToolName { get; init; } = string.Empty;

    public int ConsumableId { get; init; }

    public string ConsumableName { get; init; } = string.Empty;

    public ToolConsumableRelationshipType RelationshipType { get; init; }

    public string? Notes { get; init; }
}

public sealed class WorkshopLookupExportRow
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    public int SortOrder { get; init; }

    public bool IsActive { get; init; }
}
