namespace ModelKitManager.Desktop.Services;

public sealed record ImportFileSelection(string FileName, string Location, byte[] Contents);

public interface IImportFileOpenService
{
    Task<ImportFileSelection?> SelectScalematesCsvAsync(CancellationToken cancellationToken);
}
