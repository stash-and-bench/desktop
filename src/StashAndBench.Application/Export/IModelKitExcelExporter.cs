namespace StashAndBench.Application.Export;

public interface IModelKitExcelExporter
{
    Task<byte[]> ExportAsync(CancellationToken cancellationToken);
}
