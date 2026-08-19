namespace ModelKitManager.Application.ConsumablePhotos;

public enum ConsumablePhotoProcessingError
{
    SourceTooLarge,
    PixelCountTooLarge,
    UnsupportedFormat,
    AnimatedImage,
    InvalidImage,
    DecodeFailed,
    ResizeFailed,
    StoredImageTooLarge,
    ThumbnailFailed,
    InsufficientMemory
}

public sealed class ConsumablePhotoProcessingException : Exception
{
    public ConsumablePhotoProcessingException(
        ConsumablePhotoProcessingError error,
        string message,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Error = error;
    }

    public ConsumablePhotoProcessingError Error { get; }
}
