namespace ModelKitManager.Application.ModelKits;

public interface IModelKitService
{
    Task<bool> HasAnyAsync(CancellationToken cancellationToken = default);

    /// <summary>Restores a trashed kit to Owned. Returns false for missing or non-trashed kits.</summary>
    Task<bool> RestoreAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ModelKitListItemDto>> ListAsync(
        ModelKitListQuery? query = null,
        CancellationToken cancellationToken = default);

    Task<ModelKitDetailsDto?> GetDetailsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<SaveModelKitResult> CreateAsync(
        ModelKitSaveDto modelKit,
        CancellationToken cancellationToken = default);

    Task<SaveModelKitResult> UpdateAsync(
        int id,
        ModelKitSaveDto modelKit,
        CancellationToken cancellationToken = default);

    Task<DeleteModelKitResult> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default);
}
