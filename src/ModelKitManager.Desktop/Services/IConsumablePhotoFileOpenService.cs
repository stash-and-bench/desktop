namespace ModelKitManager.Desktop.Services;

public sealed class ConsumablePhotoFileSelection : IAsyncDisposable
{
    public ConsumablePhotoFileSelection(string fileName, Stream content)
    {
        FileName = fileName;
        Content = content;
    }

    public string FileName { get; }

    public Stream Content { get; }

    public ValueTask DisposeAsync()
    {
        return Content.DisposeAsync();
    }
}

public interface IConsumablePhotoFileOpenService
{
    Task<ConsumablePhotoFileSelection?> SelectAsync(
        CancellationToken cancellationToken = default);
}
