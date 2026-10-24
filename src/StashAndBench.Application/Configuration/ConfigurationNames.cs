namespace StashAndBench.Application.Configuration;

// Shared by the application validators and the desktop composition root.
public static class ConfigurationNames
{
    public const string SettingsFileName = "appsettings.json";

    public static class ConnectionStrings { }

    public static class Sections
    {
        public const string Backup = "Backup";
        public const string Currency = "Currency";
        public const string ConsumablePhotos = "ConsumablePhotos";
    }

    public static class Values
    {
        public const string FallbackBackupFolder = "FallbackBackupFolder";
        public const string BaseCurrencies = "BaseCurrencies";
        public const string LocalCurrency = "LocalCurrency";
        public const string DefaultOriginalCurrency = "DefaultOriginalCurrency";
        public const string ExchangeRateApiBaseUrl = "ExchangeRateApiBaseUrl";
        public const string ExchangeRates = "ExchangeRates";
        public const string MaximumSourceFileSizeBytes = "MaximumSourceFileSizeBytes";
        public const string MaximumSourcePixelCount = "MaximumSourcePixelCount";
        public const string MaximumStoredImageDimension = "MaximumStoredImageDimension";
        public const string MaximumStoredImageSizeBytes = "MaximumStoredImageSizeBytes";
        public const string ThumbnailMaximumDimension = "ThumbnailMaximumDimension";
        public const string MaximumThumbnailSizeBytes = "MaximumThumbnailSizeBytes";
        public const string Theme = "Theme";
        public const string KitNameColumnWidth = "KitNameColumnWidth";
    }
}
