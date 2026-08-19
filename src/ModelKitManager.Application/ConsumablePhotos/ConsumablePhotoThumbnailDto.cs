namespace ModelKitManager.Application.ConsumablePhotos;

public sealed class ConsumablePhotoThumbnailDto
{
    public int ConsumableId { get; init; }

    public required byte[] Content { get; init; }

    public required string ContentType { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    public int ContentLength { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }
}
