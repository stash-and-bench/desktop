namespace ModelKitManager.Application.ConsumablePhotos;

public interface IConsumablePhotoProcessor
{
    Task<ProcessedConsumablePhoto> ProcessAsync(
        Stream source,
        CancellationToken cancellationToken = default);
}
