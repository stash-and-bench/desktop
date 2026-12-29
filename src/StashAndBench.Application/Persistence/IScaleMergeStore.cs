using StashAndBench.Application.Lookups;

namespace StashAndBench.Application.Persistence;

public interface IScaleMergeStore
{
    Task<ScaleMergePreview?> PreviewAsync(LookupValueDto source, LookupValueDto target, CancellationToken cancellationToken);
    Task<bool> TryMergeAsync(ScaleMergePreview preview, CancellationToken cancellationToken);
}
