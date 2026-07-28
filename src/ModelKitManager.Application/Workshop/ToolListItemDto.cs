using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

public sealed record ToolListItemDto(
    int Id,
    string Name,
    string Category,
    string? Manufacturer,
    string? ProductCode,
    int Quantity,
    ToolStatus Status,
    ToolCondition Condition,
    string? StorageLocation,
    DateOnly? PurchaseDate,
    DateOnly? NextMaintenanceDate,
    bool IsFavorite,
    bool IsMaintenanceTrackingEnabled,
    ToolMaintenanceState MaintenanceState);
