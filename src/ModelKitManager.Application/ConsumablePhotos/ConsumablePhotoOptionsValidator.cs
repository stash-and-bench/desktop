using ModelKitManager.Application.Configuration;
namespace ModelKitManager.Application.ConsumablePhotos;

public static class ConsumablePhotoOptionsValidator
{
    public static void Validate(ConsumablePhotoOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();
        RequirePositive(
            options.MaximumSourceFileSizeBytes,
            ConfigurationNames.Values.MaximumSourceFileSizeBytes,
            errors);
        RequirePositive(
            options.MaximumSourcePixelCount,
            ConfigurationNames.Values.MaximumSourcePixelCount,
            errors);
        RequirePositive(
            options.MaximumStoredImageDimension,
            ConfigurationNames.Values.MaximumStoredImageDimension,
            errors);
        RequirePositive(
            options.MaximumStoredImageSizeBytes,
            ConfigurationNames.Values.MaximumStoredImageSizeBytes,
            errors);
        RequirePositive(
            options.ThumbnailMaximumDimension,
            ConfigurationNames.Values.ThumbnailMaximumDimension,
            errors);
        RequirePositive(
            options.MaximumThumbnailSizeBytes,
            ConfigurationNames.Values.MaximumThumbnailSizeBytes,
            errors);

        if (options.ThumbnailMaximumDimension
            > options.MaximumStoredImageDimension)
        {
            errors.Add(
                $"{ConfigurationNames.Sections.ConsumablePhotos}:{ConfigurationNames.Values.ThumbnailMaximumDimension} must not exceed "
                + $"{ConfigurationNames.Sections.ConsumablePhotos}:{ConfigurationNames.Values.MaximumStoredImageDimension}.");
        }

        if (options.MaximumThumbnailSizeBytes
            > options.MaximumStoredImageSizeBytes)
        {
            errors.Add(
                $"{ConfigurationNames.Sections.ConsumablePhotos}:{ConfigurationNames.Values.MaximumThumbnailSizeBytes} must not exceed "
                + $"{ConfigurationNames.Sections.ConsumablePhotos}:{ConfigurationNames.Values.MaximumStoredImageSizeBytes}.");
        }

        if (options.MaximumStoredImageSizeBytes
            > options.MaximumSourceFileSizeBytes)
        {
            errors.Add(
                $"{ConfigurationNames.Sections.ConsumablePhotos}:{ConfigurationNames.Values.MaximumStoredImageSizeBytes} must not exceed "
                + $"{ConfigurationNames.Sections.ConsumablePhotos}:{ConfigurationNames.Values.MaximumSourceFileSizeBytes}.");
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
            errors.Add($"{ConfigurationNames.Sections.ConsumablePhotos}:{settingName} must be greater than zero.");
        }
    }
}
