using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Application.Workshop;

namespace ModelKitManager.Application.Persistence;

public interface IWorkshopStore
{
    Task<IReadOnlyList<ToolListItemDto>> ListToolItemsAsync(
        ToolListQuery query,
        CancellationToken cancellationToken = default);

    Task<ToolDetailsDto?> GetToolDetailsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<bool> ToolCategoryIsReferencedAsync(
        int categoryId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Tool>> ListToolsAsync(CancellationToken cancellationToken = default);

    Task<Tool?> GetToolAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> ToolExistsAsync(int id, CancellationToken cancellationToken = default);

    Task<Tool> AddToolAsync(Tool tool, CancellationToken cancellationToken = default);

    Task<bool> UpdateToolAsync(Tool tool, CancellationToken cancellationToken = default);

    Task<bool> DeleteToolAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ToolMaintenanceRecord>> ListMaintenanceRecordsAsync(
        int toolId,
        CancellationToken cancellationToken = default);

    Task<ToolMaintenanceRecord?> GetMaintenanceRecordAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ToolMaintenanceRecord> AddMaintenanceRecordAsync(
        ToolMaintenanceRecord maintenanceRecord,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateMaintenanceRecordAsync(
        ToolMaintenanceRecord maintenanceRecord,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteMaintenanceRecordAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Consumable>> ListConsumablesAsync(
        CancellationToken cancellationToken = default);

    Task<Consumable?> GetConsumableAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<bool> ConsumableExistsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<Consumable> AddConsumableAsync(
        Consumable consumable,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateConsumableAsync(
        Consumable consumable,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteConsumableAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ToolConsumable>> ListToolConsumablesAsync(
        int toolId,
        CancellationToken cancellationToken = default);

    Task<bool> ToolConsumableExistsAsync(
        int toolId,
        int consumableId,
        ToolConsumableRelationshipType relationshipType,
        CancellationToken cancellationToken = default);

    Task<ToolConsumable> AddToolConsumableAsync(
        ToolConsumable toolConsumable,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteToolConsumableAsync(
        int toolId,
        int consumableId,
        ToolConsumableRelationshipType relationshipType,
        CancellationToken cancellationToken = default);
}
