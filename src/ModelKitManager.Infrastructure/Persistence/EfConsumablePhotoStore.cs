using Microsoft.EntityFrameworkCore;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Entities;

namespace ModelKitManager.Infrastructure.Persistence;

internal sealed class EfConsumablePhotoStore : IConsumablePhotoStore
{
    private readonly IDbContextFactory<ModelKitManagerDbContext> _dbContextFactory;

    public EfConsumablePhotoStore(
        IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task<ConsumablePhotoDto?> GetAsync(
        int consumableId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ConsumablePhotos
            .AsNoTracking()
            .Where(photo => photo.ConsumableId == consumableId)
            .Select(photo => new ConsumablePhotoDto
            {
                ConsumableId = photo.ConsumableId,
                Content = photo.Content,
                ContentType = photo.ContentType,
                Width = photo.Width,
                Height = photo.Height,
                ContentLength = photo.ContentLength,
                CreatedAt = photo.CreatedAt,
                UpdatedAt = photo.UpdatedAt
            })
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ConsumablePhotoThumbnailDto?> GetThumbnailAsync(
        int consumableId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ConsumablePhotos
            .AsNoTracking()
            .Where(photo => photo.ConsumableId == consumableId)
            .Select(photo => new ConsumablePhotoThumbnailDto
            {
                ConsumableId = photo.ConsumableId,
                Content = photo.ThumbnailContent,
                ContentType = photo.ContentType,
                Width = photo.ThumbnailWidth,
                Height = photo.ThumbnailHeight,
                ContentLength = photo.ThumbnailContentLength,
                UpdatedAt = photo.UpdatedAt
            })
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> SetAsync(
        int consumableId,
        ProcessedConsumablePhoto photo,
        CancellationToken cancellationToken = default)
    {
        ProcessedConsumablePhotoValidator.Validate(photo);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        if (!await dbContext.Consumables.AnyAsync(
                consumable => consumable.Id == consumableId,
                cancellationToken))
        {
            return false;
        }

        var entity = await dbContext.ConsumablePhotos.SingleOrDefaultAsync(
            existing => existing.ConsumableId == consumableId,
            cancellationToken);
        if (entity is null)
        {
            entity = new ConsumablePhoto { ConsumableId = consumableId };
            dbContext.ConsumablePhotos.Add(entity);
        }

        ApplyValues(entity, photo);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task RemoveAsync(
        int consumableId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.ConsumablePhotos.SingleOrDefaultAsync(
            photo => photo.ConsumableId == consumableId,
            cancellationToken);
        if (entity is null)
        {
            return;
        }

        dbContext.ConsumablePhotos.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static void ApplyValues(
        ConsumablePhoto target,
        ProcessedConsumablePhoto source)
    {
        target.Content = source.Content;
        target.ThumbnailContent = source.ThumbnailContent;
        target.ContentType = source.ContentType;
        target.Width = source.Width;
        target.Height = source.Height;
        target.ContentLength = source.Content.Length;
        target.ThumbnailWidth = source.ThumbnailWidth;
        target.ThumbnailHeight = source.ThumbnailHeight;
        target.ThumbnailContentLength = source.ThumbnailContent.Length;
    }
}
