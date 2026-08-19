namespace ModelKitManager.Application.ConsumablePhotos;

public static class ProcessedConsumablePhotoValidator
{
    private static readonly HashSet<string> SupportedContentTypes =
        new(StringComparer.Ordinal)
        {
            "image/jpeg",
            "image/png",
            "image/webp"
        };

    public static void Validate(ProcessedConsumablePhoto photo)
    {
        ArgumentNullException.ThrowIfNull(photo);

        if (photo.Content.Length == 0)
        {
            throw new ArgumentException(
                "Processed photo content must not be empty.",
                nameof(photo));
        }

        if (photo.ThumbnailContent.Length == 0)
        {
            throw new ArgumentException(
                "Processed photo thumbnail content must not be empty.",
                nameof(photo));
        }

        if (!SupportedContentTypes.Contains(photo.ContentType))
        {
            throw new ArgumentException(
                "Processed photo content type is not supported.",
                nameof(photo));
        }

        if (photo.Width <= 0
            || photo.Height <= 0
            || photo.ThumbnailWidth <= 0
            || photo.ThumbnailHeight <= 0)
        {
            throw new ArgumentException(
                "Processed photo dimensions must be greater than zero.",
                nameof(photo));
        }
    }
}
