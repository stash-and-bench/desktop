namespace ModelKitManager.Application.Export;

public interface IModelKitExcelExporter
{
    Task<byte[]> ExportAsync(CancellationToken cancellationToken);
}
