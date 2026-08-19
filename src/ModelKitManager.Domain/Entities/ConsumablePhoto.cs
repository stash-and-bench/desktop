namespace ModelKitManager.Domain.Entities;

public sealed class ConsumablePhoto
{
    public int ConsumableId { get; set; }

    public Consumable? Consumable { get; set; }

    public byte[] Content { get; set; } = [];

    public byte[] ThumbnailContent { get; set; } = [];

    public string ContentType { get; set; } = string.Empty;

    public int Width { get; set; }

    public int Height { get; set; }

    public int ContentLength { get; set; }

    public int ThumbnailWidth { get; set; }

    public int ThumbnailHeight { get; set; }

    public int ThumbnailContentLength { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
