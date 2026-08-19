namespace ModelKitManager.Application.ConsumablePhotos;

public sealed class ConsumablePhotoOptions
{
    public int MaximumSourceFileSizeBytes { get; set; } = 20 * 1024 * 1024;

    public long MaximumSourcePixelCount { get; set; } = 40_000_000;

    public int MaximumStoredImageDimension { get; set; } = 1920;

    public int MaximumStoredImageSizeBytes { get; set; } = 5 * 1024 * 1024;

    public int ThumbnailMaximumDimension { get; set; } = 256;

    public int MaximumThumbnailSizeBytes { get; set; } = 256 * 1024;
}
