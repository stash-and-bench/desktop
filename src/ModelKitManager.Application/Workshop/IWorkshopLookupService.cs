namespace ModelKitManager.Application.Workshop;

public interface IWorkshopLookupService
{
    Task<IReadOnlyList<WorkshopLookupValueDto>> ListAsync(
        WorkshopLookupType lookupType,
        bool activeOnly = false,
        CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<WorkshopLookupValueDto>> CreateAsync(
        WorkshopLookupType lookupType,
        WorkshopLookupSaveDto value,
        CancellationToken cancellationToken = default);

    Task<WorkshopSaveResult<WorkshopLookupValueDto>> UpdateAsync(
        WorkshopLookupType lookupType,
        int id,
        WorkshopLookupSaveDto value,
        CancellationToken cancellationToken = default);

    Task<DeleteWorkshopLookupResult> DeleteAsync(
        WorkshopLookupType lookupType,
        int id,
        CancellationToken cancellationToken = default);
}
