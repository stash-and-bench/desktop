using Avalonia.Media;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.Logging;

namespace ModelKitManager.Desktop.Services;

public sealed class ConsumablePhotoBitmapService
    : IConsumablePhotoBitmapService
{
    private readonly ILogger<ConsumablePhotoBitmapService> _logger;

    public ConsumablePhotoBitmapService(
        ILogger<ConsumablePhotoBitmapService> logger)
    {
        _logger = logger;
    }

    public bool TryCreate(byte[] content, out IImage? image)
    {
        ArgumentNullException.ThrowIfNull(content);
        image = null;
        if (content.Length == 0)
        {
            return false;
        }

        try
        {
            using var stream = new MemoryStream(content, writable: false);
            image = new Bitmap(stream);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Could not decode a consumable photo containing {ContentLength} bytes.",
                content.Length);
            return false;
        }
    }
}
