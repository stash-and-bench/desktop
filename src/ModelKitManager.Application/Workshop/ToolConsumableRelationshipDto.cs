using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

public sealed record ToolConsumableRelationshipDto
{
    public ToolConsumableRelationshipDto(
        int toolId,
        string toolName,
        string toolCategory,
        string? toolManufacturer,
        ToolStatus toolStatus,
        int consumableId,
        string consumableName,
        string? consumableManufacturer,
        string? consumableProductCode,
        ConsumableTrackingMode consumableTrackingMode,
        decimal? currentQuantity,
        ConsumableQuantityUnit? quantityUnit,
        ConsumableApproximateLevel? approximateLevel,
        decimal? minimumQuantity,
        ConsumableStockState stockState,
        string? storageLocation,
        ToolConsumableRelationshipType relationshipType,
        string? notes,
        DateTimeOffset createdAt)
    {
        ToolId = toolId;
        ToolName = toolName;
        ToolCategory = toolCategory;
        ToolManufacturer = toolManufacturer;
        ToolStatus = toolStatus;
        ConsumableId = consumableId;
        ConsumableName = consumableName;
        ConsumableManufacturer = consumableManufacturer;
        ConsumableProductCode = consumableProductCode;
        ConsumableTrackingMode = consumableTrackingMode;
        CurrentQuantity = currentQuantity;
        QuantityUnit = quantityUnit;
        ApproximateLevel = approximateLevel;
        MinimumQuantity = minimumQuantity;
        StockState = stockState;
        StorageLocation = storageLocation;
        RelationshipType = relationshipType;
        Notes = notes;
        CreatedAt = createdAt;
    }

    public int ToolId { get; init; }

    public string ToolName { get; init; }

    public string ToolCategory { get; init; }

    public string? ToolManufacturer { get; init; }

    public ToolStatus ToolStatus { get; init; }

    public int ConsumableId { get; init; }

    public string ConsumableName { get; init; }

    public string? ConsumableManufacturer { get; init; }

    public string? ConsumableProductCode { get; init; }

    public ConsumableTrackingMode ConsumableTrackingMode { get; init; }

    public decimal? CurrentQuantity { get; init; }

    public ConsumableQuantityUnit? QuantityUnit { get; init; }

    public ConsumableApproximateLevel? ApproximateLevel { get; init; }

    public decimal? MinimumQuantity { get; init; }

    public ConsumableStockState StockState { get; init; }

    public string? StorageLocation { get; init; }

    public ToolConsumableRelationshipType RelationshipType { get; init; }

    public string? Notes { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}
