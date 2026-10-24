using System.ComponentModel.DataAnnotations;

namespace ModelKitManager.Application.ConsumablePhotos;

public sealed class ConsumablePhotoOptions
{
    [Range(1, int.MaxValue)]
    public int MaximumSourceFileSizeBytes { get; set; } = 20 * 1024 * 1024;

    [Range(typeof(long), "1", "9223372036854775807")]
    public long MaximumSourcePixelCount { get; set; } = 40_000_000;

    [Range(1, int.MaxValue)]
    public int MaximumStoredImageDimension { get; set; } = 1920;

    [Range(1, int.MaxValue)]
    public int MaximumStoredImageSizeBytes { get; set; } = 5 * 1024 * 1024;

    [Range(1, int.MaxValue)]
    public int ThumbnailMaximumDimension { get; set; } = 256;

    [Range(1, int.MaxValue)]
    public int MaximumThumbnailSizeBytes { get; set; } = 256 * 1024;
}
