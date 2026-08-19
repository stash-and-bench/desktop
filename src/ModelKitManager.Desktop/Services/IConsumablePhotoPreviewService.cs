namespace ModelKitManager.Desktop.Services;

public interface IConsumablePhotoPreviewService
{
    Task<bool> ShowAsync(
        string title,
        byte[] content,
        CancellationToken cancellationToken = default);
}
