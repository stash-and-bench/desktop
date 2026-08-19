namespace ModelKitManager.Application.ConsumablePhotos;

public interface IConsumablePhotoService
{
    Task<ConsumablePhotoDto?> GetAsync(
        int consumableId,
        CancellationToken cancellationToken = default);

    Task<ConsumablePhotoThumbnailDto?> GetThumbnailAsync(
        int consumableId,
        CancellationToken cancellationToken = default);

    Task SetAsync(
        int consumableId,
        ProcessedConsumablePhoto photo,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(
        int consumableId,
        CancellationToken cancellationToken = default);
}
