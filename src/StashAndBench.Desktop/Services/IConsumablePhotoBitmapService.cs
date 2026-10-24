using Avalonia.Media;

namespace StashAndBench.Desktop.Services;

public interface IConsumablePhotoBitmapService
{
    bool TryCreate(byte[] content, out IImage? image);
}
