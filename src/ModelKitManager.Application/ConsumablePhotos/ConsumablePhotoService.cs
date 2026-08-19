using ModelKitManager.Application.Persistence;

namespace ModelKitManager.Application.ConsumablePhotos;

internal sealed class ConsumablePhotoService : IConsumablePhotoService
{
    private readonly IConsumablePhotoStore _store;

    public ConsumablePhotoService(IConsumablePhotoStore store)
    {
        _store = store;
    }

    public Task<ConsumablePhotoDto?> GetAsync(
        int consumableId,
        CancellationToken cancellationToken = default)
    {
        ValidateConsumableId(consumableId);
        return _store.GetAsync(consumableId, cancellationToken);
    }

    public Task<ConsumablePhotoThumbnailDto?> GetThumbnailAsync(
        int consumableId,
        CancellationToken cancellationToken = default)
    {
        ValidateConsumableId(consumableId);
        return _store.GetThumbnailAsync(consumableId, cancellationToken);
    }

    public async Task SetAsync(
        int consumableId,
        ProcessedConsumablePhoto photo,
        CancellationToken cancellationToken = default)
    {
        ValidateConsumableId(consumableId);
        ProcessedConsumablePhotoValidator.Validate(photo);

        if (!await _store.SetAsync(consumableId, photo, cancellationToken))
        {
            throw new KeyNotFoundException(
                $"Consumable {consumableId} does not exist.");
        }
    }

    public Task RemoveAsync(
        int consumableId,
        CancellationToken cancellationToken = default)
    {
        ValidateConsumableId(consumableId);
        return _store.RemoveAsync(consumableId, cancellationToken);
    }

    private static void ValidateConsumableId(int consumableId)
    {
        if (consumableId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(consumableId),
                "Consumable ID must be greater than zero.");
        }
    }
}
