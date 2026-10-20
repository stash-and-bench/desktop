using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Application.Import;

public interface IScalematesCsvImporter
{
    Task<ScalematesImportResult> ImportAsync(
        Stream csvStream,
        KitStatus status,
        CancellationToken cancellationToken = default,
        IProgress<ScalematesImportProgress>? progress = null,
        ScalematesImportOptions? options = null);

    // Reads and validates without creating kits or lookups. Counts are a snapshot;
    // import always checks the current catalog again.
    Task<ScalematesImportResult> ValidateAsync(
        Stream csvStream,
        CancellationToken cancellationToken = default,
        IProgress<ScalematesImportProgress>? progress = null,
        ScalematesImportOptions? options = null);
}
