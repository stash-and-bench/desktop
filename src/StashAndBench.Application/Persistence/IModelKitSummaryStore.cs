using StashAndBench.Application.ModelKits;

namespace StashAndBench.Application.Persistence;

public interface IModelKitSummaryStore
{
    /// <summary>Streams summary inputs for all non-trashed kits without entity materialization.</summary>
    IAsyncEnumerable<ModelKitSummaryInput> ReadAsync(CancellationToken cancellationToken = default);
}
