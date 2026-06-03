namespace ModelKitManager.Application.Export;

public interface IModelKitCsvExporter
{
    Task<byte[]> ExportAsync(CancellationToken cancellationToken);
}
