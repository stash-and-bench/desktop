using Avalonia.Media;

namespace ModelKitManager.Desktop.Services;

public interface IConsumableThumbnailCache
{
    Task<IImage?> AcquireAsync(
        int consumableId,
        CancellationToken cancellationToken = default);

    void Release(int consumableId);

    void Clear();
}
