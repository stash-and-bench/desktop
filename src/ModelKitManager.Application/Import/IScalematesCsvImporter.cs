using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Import;

public interface IScalematesCsvImporter
{
    Task<ScalematesImportResult> ImportAsync(
        Stream csvStream,
        KitStatus status,
        CancellationToken cancellationToken = default);
}
