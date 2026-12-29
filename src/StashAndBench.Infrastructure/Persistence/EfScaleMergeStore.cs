using Microsoft.EntityFrameworkCore;
using StashAndBench.Application.Lookups;
using StashAndBench.Application.Persistence;
using StashAndBench.Domain.Enums;

namespace StashAndBench.Infrastructure.Persistence;

public sealed class EfScaleMergeStore : IScaleMergeStore
{
    private readonly IDbContextFactory<StashAndBenchDbContext> _factory;
    private readonly TimeProvider _timeProvider;

    public EfScaleMergeStore(IDbContextFactory<StashAndBenchDbContext> factory, TimeProvider timeProvider)
    {
        _factory = factory;
        _timeProvider = timeProvider;
    }

    public async Task<ScaleMergePreview?> PreviewAsync(LookupValueDto source, LookupValueDto target,
        CancellationToken cancellationToken)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        return await ReadPreviewAsync(db, source, target, cancellationToken);
    }

    public async Task<bool> TryMergeAsync(ScaleMergePreview preview, CancellationToken cancellationToken)
    {
        await using var db = await _factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await ReadPreviewAsync(db, preview.Source, preview.Target, cancellationToken) != preview) return false;

        // The FK clears assignments on deletion. Move every kit, including trash, before removing the scale.
        var now = _timeProvider.GetUtcNow();
        var moved = await db.ModelKits.Where(kit => kit.ScaleId == preview.Source.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(kit => kit.ScaleId, preview.Target.Id)
                .SetProperty(kit => kit.UpdatedAt, now), cancellationToken);
        if (moved != preview.KitCount) return false;

        var removed = await db.Scales.Where(scale => scale.Id == preview.Source.Id)
            .ExecuteDeleteAsync(cancellationToken);
        if (removed != 1) return false;
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static async Task<ScaleMergePreview?> ReadPreviewAsync(StashAndBenchDbContext db,
        LookupValueDto source, LookupValueDto target, CancellationToken cancellationToken)
    {
        if (!ScaleMergePreview.CanMerge(source, target)) return null;
        var matches = await db.Scales.CountAsync(scale =>
            (scale.Id == source.Id && scale.Name == source.Name && scale.IsActive == source.IsActive)
            || (scale.Id == target.Id && scale.Name == target.Name && scale.IsActive), cancellationToken);
        if (matches != 2) return null;

        var counts = await db.ModelKits.Where(kit => kit.ScaleId == source.Id)
            .GroupBy(kit => kit.ScaleId)
            .Select(group => new { Total = group.Count(), Trashed = group.Count(kit => kit.Status == KitStatus.Trashed) })
            .SingleOrDefaultAsync(cancellationToken);
        return new(source, target, counts?.Total ?? 0, counts?.Trashed ?? 0);
    }
}
