using Avalonia.Media;

namespace ModelKitManager.Desktop.Services;

public interface IConsumablePhotoBitmapService
{
    bool TryCreate(byte[] content, out IImage? image);
}
