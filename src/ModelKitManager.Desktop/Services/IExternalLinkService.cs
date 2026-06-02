namespace ModelKitManager.Desktop.Services;

public interface IExternalLinkService
{
    Task<bool> OpenAsync(string url);
}
