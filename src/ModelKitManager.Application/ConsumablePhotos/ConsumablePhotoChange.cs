namespace ModelKitManager.Application.ConsumablePhotos;

public enum ConsumablePhotoChangeKind
{
    Unchanged = 0,
    Replace = 1,
    Remove = 2
}

public sealed class ConsumablePhotoChange
{
    private ConsumablePhotoChange(
        ConsumablePhotoChangeKind kind,
        ProcessedConsumablePhoto? photo)
    {
        Kind = kind;
        Photo = photo;
    }

    public ConsumablePhotoChangeKind Kind { get; }

    public ProcessedConsumablePhoto? Photo { get; }

    public static ConsumablePhotoChange Unchanged { get; } =
        new(ConsumablePhotoChangeKind.Unchanged, null);

    public static ConsumablePhotoChange Remove { get; } =
        new(ConsumablePhotoChangeKind.Remove, null);

    public static ConsumablePhotoChange Replace(ProcessedConsumablePhoto photo)
    {
        ArgumentNullException.ThrowIfNull(photo);
        ProcessedConsumablePhotoValidator.Validate(photo);
        return new ConsumablePhotoChange(ConsumablePhotoChangeKind.Replace, photo);
    }
}
