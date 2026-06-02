namespace ModelKitManager.Application.Lookups;

public interface ILookupManagementService
{
    Task<IReadOnlyList<LookupValueDto>> ListAsync(
        LookupType lookupType,
        bool activeOnly = false,
        CancellationToken cancellationToken = default);

    Task<SaveLookupResult> CreateAsync(
        LookupType lookupType,
        string name,
        CancellationToken cancellationToken = default);

    Task<SaveLookupResult> UpdateAsync(
        LookupType lookupType,
        int id,
        string name,
        CancellationToken cancellationToken = default);

    Task<SetLookupActiveResult> SetActiveAsync(
        LookupType lookupType,
        int id,
        bool isActive,
        CancellationToken cancellationToken = default);
}
