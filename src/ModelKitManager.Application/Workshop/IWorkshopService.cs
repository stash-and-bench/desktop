using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Workshop;

public interface IWorkshopService
{
    Task<IReadOnlyList<ToolListItemDto>> ListToolItemsAsync(
        ToolListQuery? query = null,
        CancellationToken cancellationToken = default);

    Task<ToolDetailsDto?> GetToolDetailsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Tool>> ListToolsAsync(CancellationToken cancellationToken = default);

    Task<Tool?> GetToolAsync(int id, CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<Tool>> CreateToolAsync(
        Tool tool,
        CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<Tool>> UpdateToolAsync(
        int id,
        Tool tool,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteToolAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ToolMaintenanceRecord>> ListMaintenanceRecordsAsync(
        int toolId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ToolMaintenanceRecordDto>> ListMaintenanceHistoryAsync(
        int toolId,
        CancellationToken cancellationToken = default);

    Task<ToolMaintenanceRecordDto?> GetMaintenanceRecordDetailsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MaintenanceDueItemDto>> ListMaintenanceDueAsync(
        MaintenanceDueQuery? query = null,
        CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<ToolMaintenanceRecord>> CreateMaintenanceRecordAsync(
        ToolMaintenanceRecord maintenanceRecord,
        CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<ToolMaintenanceRecord>> UpdateMaintenanceRecordAsync(
        int id,
        ToolMaintenanceRecord maintenanceRecord,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteMaintenanceRecordAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConsumableListItemDto>> ListConsumableItemsAsync(
        ConsumableListQuery? query = null,
        CancellationToken cancellationToken = default);

    Task<ConsumableDetailsDto?> GetConsumableDetailsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Consumable>> ListConsumablesAsync(
        CancellationToken cancellationToken = default);

    Task<Consumable?> GetConsumableAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<Consumable>> CreateConsumableAsync(
        Consumable consumable,
        CancellationToken cancellationToken = default);

    async Task<WorkshopSaveResult<Consumable>> CreateConsumableAsync(
        Consumable consumable,
        ProcessedConsumablePhoto? photo,
        CancellationToken cancellationToken = default)
    {
        if (photo is not null)
        {
            throw new NotSupportedException(
                "This Workshop service does not support atomic photo creation.");
        }

        return await CreateConsumableAsync(consumable, cancellationToken);
    }

    Task<WorkshopSaveResult<Consumable>> UpdateConsumableAsync(
        int id,
        Consumable consumable,
        CancellationToken cancellationToken = default);

    async Task<WorkshopSaveResult<Consumable>> UpdateConsumableAsync(
        int id,
        Consumable consumable,
        ConsumablePhotoChange photoChange,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(photoChange);
        if (photoChange.Kind != ConsumablePhotoChangeKind.Unchanged)
        {
            throw new NotSupportedException(
                "This Workshop service does not support atomic photo updates.");
        }

        return await UpdateConsumableAsync(id, consumable, cancellationToken);
    }

    Task<bool> DeleteConsumableAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<Consumable>> AdjustConsumableQuantityAsync(
        int id,
        decimal adjustment,
        CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<Consumable>> SetConsumableQuantityAsync(
        int id,
        decimal quantity,
        CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<Consumable>> SetConsumableApproximateLevelAsync(
        int id,
        ConsumableApproximateLevel level,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ToolConsumable>> ListToolConsumablesAsync(
        int toolId,
        CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<ToolConsumable>> AddToolConsumableAsync(
        ToolConsumable toolConsumable,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteToolConsumableAsync(
        int toolId,
        int consumableId,
        ToolConsumableRelationshipType relationshipType,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ToolConsumableRelationshipDto>>
        ListToolConsumableRelationshipsForToolAsync(
            int toolId,
            CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ToolConsumableRelationshipDto>>
        ListToolConsumableRelationshipsForConsumableAsync(
            int consumableId,
            CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConsumableRelationshipCandidateDto>>
        SearchConsumableRelationshipCandidatesAsync(
            int toolId,
            ToolConsumableRelationshipType relationshipType,
            string? searchText,
            CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ToolRelationshipCandidateDto>>
        SearchToolRelationshipCandidatesAsync(
            int consumableId,
            ToolConsumableRelationshipType relationshipType,
            string? searchText,
            CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<ToolConsumable>> UpdateToolConsumableAsync(
        int toolId,
        int consumableId,
        ToolConsumableRelationshipType originalRelationshipType,
        ToolConsumable toolConsumable,
        CancellationToken cancellationToken = default);

    Task<int> CountRelatedConsumablesForToolAsync(
        int toolId,
        CancellationToken cancellationToken = default);

    Task<int> CountRelatedToolsForConsumableAsync(
        int consumableId,
        CancellationToken cancellationToken = default);
}
