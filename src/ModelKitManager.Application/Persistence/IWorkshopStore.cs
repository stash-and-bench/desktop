using ModelKitManager.Application.ConsumablePhotos;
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

    Task<IReadOnlyList<ToolMaintenanceRecordDto>> ListMaintenanceHistoryAsync(
        int toolId,
        CancellationToken cancellationToken = default);

    Task<ToolMaintenanceRecordDto?> GetMaintenanceRecordDetailsAsync(
        int id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Uses the record with the greatest maintenance date and then greatest ID
    /// for each tool. That record alone supplies the active next-maintenance date.
    /// </summary>
    Task<IReadOnlyList<MaintenanceDueItemDto>> ListMaintenanceDueItemsAsync(
        MaintenanceDueQuery query,
        DateOnly today,
        DateOnly upcomingWindowEnd,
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

    Task<IReadOnlyList<ConsumableListItemDto>> ListConsumableItemsAsync(
        ConsumableListQuery query,
        DateOnly today,
        DateOnly expiringSoonWindowEnd,
        CancellationToken cancellationToken = default);

    Task<ConsumableDetailsDto?> GetConsumableDetailsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<bool> ConsumableCategoryIsReferencedAsync(
        int categoryId,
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

    async Task<Consumable> AddConsumableAsync(
        Consumable consumable,
        ProcessedConsumablePhoto? photo,
        CancellationToken cancellationToken = default)
    {
        if (photo is not null)
        {
            throw new NotSupportedException(
                "This Workshop store does not support atomic photo creation.");
        }

        return await AddConsumableAsync(consumable, cancellationToken);
    }

    Task<bool> UpdateConsumableAsync(
        Consumable consumable,
        CancellationToken cancellationToken = default);

    // Compare the complete validated snapshot and change only stock and its timestamp.
    // Stores must never fall back to an unconditional entity update.
    Task<bool> TryUpdateConsumableStockAsync(
        Consumable expected,
        Consumable updated,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This Workshop store does not support conditional stock updates.");

    async Task<bool> UpdateConsumableAsync(
        Consumable consumable,
        ConsumablePhotoChange photoChange,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(photoChange);
        if (photoChange.Kind != ConsumablePhotoChangeKind.Unchanged)
        {
            throw new NotSupportedException(
                "This Workshop store does not support atomic photo updates.");
        }

        return await UpdateConsumableAsync(consumable, cancellationToken);
    }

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
            int maximumResults,
            CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ToolRelationshipCandidateDto>>
        SearchToolRelationshipCandidatesAsync(
            int consumableId,
            ToolConsumableRelationshipType relationshipType,
            string? searchText,
            int maximumResults,
            CancellationToken cancellationToken = default);

    Task<ToolConsumable?> UpdateToolConsumableAsync(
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
