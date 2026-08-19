using ModelKitManager.Application.ConsumablePhotos;

namespace ModelKitManager.Application.Persistence;

public interface IConsumablePhotoStore
{
    Task<ConsumablePhotoDto?> GetAsync(
        int consumableId,
        CancellationToken cancellationToken = default);

    Task<ConsumablePhotoThumbnailDto?> GetThumbnailAsync(
        int consumableId,
        CancellationToken cancellationToken = default);

    Task<bool> SetAsync(
        int consumableId,
        ProcessedConsumablePhoto photo,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(
        int consumableId,
        CancellationToken cancellationToken = default);
}
