using StashAndBench.Domain.Scales;

namespace StashAndBench.Application.Lookups;

public sealed record ScaleMergePreview(LookupValueDto Source, LookupValueDto Target, int KitCount, int TrashedCount)
{
    public static bool CanMerge(LookupValueDto source, LookupValueDto target) =>
        source.Id > 0 && target.Id > 0 && source.Id != target.Id && target.IsActive
        && ModelScaleParser.AlternateName(target.Name) is { } alternate && source.Name == alternate;
}
