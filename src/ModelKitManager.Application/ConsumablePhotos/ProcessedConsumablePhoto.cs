namespace ModelKitManager.Application.ConsumablePhotos;

public sealed class ProcessedConsumablePhoto
{
    public required byte[] Content { get; init; }

    public required byte[] ThumbnailContent { get; init; }

    public required string ContentType { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    public int ThumbnailWidth { get; init; }

    public int ThumbnailHeight { get; init; }
}
