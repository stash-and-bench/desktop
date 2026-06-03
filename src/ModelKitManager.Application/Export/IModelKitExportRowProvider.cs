namespace ModelKitManager.Application.Export;

internal interface IModelKitExportRowProvider
{
    Task<IReadOnlyList<ModelKitExportRow>> ListAsync(CancellationToken cancellationToken);
}
