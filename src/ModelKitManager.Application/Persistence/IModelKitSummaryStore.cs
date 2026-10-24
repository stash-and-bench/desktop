using ModelKitManager.Application.ModelKits;

namespace ModelKitManager.Application.Persistence;

public interface IModelKitSummaryStore
{
    /// <summary>Streams summary inputs for all non-trashed kits without entity materialization.</summary>
    IAsyncEnumerable<ModelKitSummaryInput> ReadAsync(CancellationToken cancellationToken = default);
}
