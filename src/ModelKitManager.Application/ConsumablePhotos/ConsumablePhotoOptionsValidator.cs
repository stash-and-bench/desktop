namespace ModelKitManager.Application.ConsumablePhotos;

public static class ConsumablePhotoOptionsValidator
{
    public static void Validate(ConsumablePhotoOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();
        RequirePositive(
            options.MaximumSourceFileSizeBytes,
            nameof(options.MaximumSourceFileSizeBytes),
            errors);
        RequirePositive(
            options.MaximumSourcePixelCount,
            nameof(options.MaximumSourcePixelCount),
            errors);
        RequirePositive(
            options.MaximumStoredImageDimension,
            nameof(options.MaximumStoredImageDimension),
            errors);
        RequirePositive(
            options.MaximumStoredImageSizeBytes,
            nameof(options.MaximumStoredImageSizeBytes),
            errors);
        RequirePositive(
            options.ThumbnailMaximumDimension,
            nameof(options.ThumbnailMaximumDimension),
            errors);
        RequirePositive(
            options.MaximumThumbnailSizeBytes,
            nameof(options.MaximumThumbnailSizeBytes),
            errors);

        if (options.ThumbnailMaximumDimension
            > options.MaximumStoredImageDimension)
        {
            errors.Add(
                "ConsumablePhotos:ThumbnailMaximumDimension must not exceed "
                + "ConsumablePhotos:MaximumStoredImageDimension.");
        }

        if (options.MaximumThumbnailSizeBytes
            > options.MaximumStoredImageSizeBytes)
        {
            errors.Add(
                "ConsumablePhotos:MaximumThumbnailSizeBytes must not exceed "
                + "ConsumablePhotos:MaximumStoredImageSizeBytes.");
        }

        if (options.MaximumStoredImageSizeBytes
            > options.MaximumSourceFileSizeBytes)
        {
            errors.Add(
                "ConsumablePhotos:MaximumStoredImageSizeBytes must not exceed "
                + "ConsumablePhotos:MaximumSourceFileSizeBytes.");
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", errors));
        }
    }

    private static void RequirePositive(
        long value,
        string settingName,
        ICollection<string> errors)
    {
        if (value <= 0)
        {
            errors.Add($"ConsumablePhotos:{settingName} must be greater than zero.");
        }
    }
}
