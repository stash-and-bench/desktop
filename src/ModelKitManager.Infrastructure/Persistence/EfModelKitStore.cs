using Microsoft.EntityFrameworkCore;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Entities;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class EfModelKitStore(IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
    : IModelKitStore
{
    public async Task<IReadOnlyList<ModelKit>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await WithLookups(dbContext.ModelKits.AsNoTracking())
            .OrderBy(modelKit => modelKit.Name)
            .ThenBy(modelKit => modelKit.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<ModelKit?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await WithLookups(dbContext.ModelKits.AsNoTracking())
            .SingleOrDefaultAsync(modelKit => modelKit.Id == id, cancellationToken);
    }

    public async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ModelKits
            .AsNoTracking()
            .AnyAsync(modelKit => modelKit.Id == id, cancellationToken);
    }

    public async Task<ModelKit> AddAsync(
        ModelKit modelKit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(modelKit);

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = CreateModelKit(modelKit);
        dbContext.ModelKits.Add(entity);

        await dbContext.SaveChangesAsync(cancellationToken);

        return await WithLookups(dbContext.ModelKits.AsNoTracking())
            .SingleAsync(savedModelKit => savedModelKit.Id == entity.Id, cancellationToken);
    }

    public async Task<bool> UpdateAsync(
        ModelKit modelKit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(modelKit);

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.ModelKits
            .SingleOrDefaultAsync(existingModelKit => existingModelKit.Id == modelKit.Id, cancellationToken);

        if (entity is null)
        {
            return false;
        }

        ApplyModelKitValues(entity, modelKit);

        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.ModelKits
            .SingleOrDefaultAsync(modelKit => modelKit.Id == id, cancellationToken);

        if (entity is null)
        {
            return false;
        }

        dbContext.ModelKits.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    private static IQueryable<ModelKit> WithLookups(IQueryable<ModelKit> query)
    {
        return query
            .Include(modelKit => modelKit.Manufacturer)
            .Include(modelKit => modelKit.Scale)
            .Include(modelKit => modelKit.KitKind)
            .Include(modelKit => modelKit.Seller);
    }

    private static ModelKit CreateModelKit(ModelKit source)
    {
        var target = new ModelKit();
        ApplyModelKitValues(target, source);

        return target;
    }

    private static void ApplyModelKitValues(ModelKit target, ModelKit source)
    {
        target.Name = source.Name;
        target.ManufacturerId = source.ManufacturerId;
        target.ManufacturerCode = source.ManufacturerCode;
        target.ScaleId = source.ScaleId;
        target.KitKindId = source.KitKindId;
        target.Status = source.Status;
        target.SellerId = source.SellerId;
        target.BoughtDate = source.BoughtDate;
        target.OriginalCostAmount = source.OriginalCostAmount;
        target.OriginalCostCurrency = source.OriginalCostCurrency;
        target.CostUsd = source.CostUsd;
        target.CostEur = source.CostEur;
        target.CostLocal = source.CostLocal;
        target.LocalCurrencyCode = source.LocalCurrencyCode;
        target.ExchangeRateUpdatedAt = source.ExchangeRateUpdatedAt;
        target.ExternalUrl = source.ExternalUrl;
        target.Notes = source.Notes;
    }
}
