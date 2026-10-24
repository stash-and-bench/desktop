namespace StashAndBench.Application.Export;

internal interface IModelKitExportRowProvider
{
    Task<IReadOnlyList<ModelKitExportRow>> ListAsync(CancellationToken cancellationToken);
}
