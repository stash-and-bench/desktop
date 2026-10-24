using Microsoft.EntityFrameworkCore;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using System.Text;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class EfModelKitStore
    : IModelKitStore
{
    private readonly IDbContextFactory<ModelKitManagerDbContext> _dbContextFactory;

    public EfModelKitStore(IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task<IReadOnlyList<ModelKitListItemDto>> ListItemsAsync(
        ModelKitListQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await ApplyFilters(dbContext.ModelKits.AsNoTracking(), query)
            .Select(kit => new ModelKitListItemDto
            {
                Id = kit.Id,
                Name = kit.Name,
                Manufacturer = kit.Manufacturer == null ? null : kit.Manufacturer.Name,
                ManufacturerCode = kit.ManufacturerCode,
                Scale = kit.Scale == null ? null : kit.Scale.Name,
                KitKind = kit.KitKind == null ? null : kit.KitKind.Name,
                Status = kit.Status,
                Seller = kit.Seller == null ? null : kit.Seller.Name,
                BoughtDate = kit.BoughtDate,
                OriginalCostAmount = kit.OriginalCostAmount,
                OriginalCostCurrency = kit.OriginalCostCurrency,
                CostUsd = kit.CostUsd,
                CostEur = kit.CostEur,
                CostLocal = kit.CostLocal,
                LocalCurrencyCode = kit.LocalCurrencyCode,
                ExternalUrl = kit.ExternalUrl,
                UpdatedAt = kit.UpdatedAt
            }).ToListAsync(cancellationToken);
    }

    public async Task<bool> HasAnyAsync(CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext.ModelKits.AnyAsync(cancellationToken);
    }

    public async Task<bool> SetStatusAsync(int id, KitStatus status, KitStatus? requiredStatus,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var kit = await dbContext.ModelKits.SingleOrDefaultAsync(
            kit => kit.Id == id && (!requiredStatus.HasValue || kit.Status == requiredStatus.Value),
            cancellationToken);
        if (kit is null) return false;
        kit.Status = status;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<ModelKit>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await WithLookups(dbContext.ModelKits.AsNoTracking())
            .OrderBy(modelKit => modelKit.Name)
            .ThenBy(modelKit => modelKit.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ModelKit>> ListAsync(
        ModelKitListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await ApplyFilters(
                WithLookups(dbContext.ModelKits.AsNoTracking()),
                query)
            .OrderBy(modelKit => modelKit.Name)
            .ThenBy(modelKit => modelKit.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<ModelKit?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await WithLookups(dbContext.ModelKits.AsNoTracking())
            .SingleOrDefaultAsync(modelKit => modelKit.Id == id, cancellationToken);
    }

    public async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ModelKits
            .AsNoTracking()
            .AnyAsync(modelKit => modelKit.Id == id, cancellationToken);
    }

    public async Task<ModelKit> AddAsync(
        ModelKit modelKit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(modelKit);

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        // Keep the details read inside the transaction: a canceled/failed read must
        // not leave a committed kit that the caller cannot count as saved.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var entity = CreateModelKit(modelKit);
        dbContext.ModelKits.Add(entity);

        await dbContext.SaveChangesAsync(cancellationToken);

        var saved = await WithLookups(dbContext.ModelKits.AsNoTracking())
            .SingleAsync(savedModelKit => savedModelKit.Id == entity.Id, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        await transaction.CommitAsync(CancellationToken.None);
        return saved;
    }

    public async Task<bool> UpdateAsync(
        ModelKit modelKit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(modelKit);

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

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
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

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

    private static IQueryable<ModelKit> ApplyFilters(
        IQueryable<ModelKit> query,
        ModelKitListQuery filter)
    {
        if (!filter.IncludeTrashed && filter.Status != KitStatus.Trashed)
        {
            query = query.Where(modelKit => modelKit.Status != KitStatus.Trashed);
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            var searchPattern = CreateContainsLikePattern(filter.SearchText);
            query = query.Where(modelKit =>
                EF.Functions.Like(
                    EF.Functions.Collate(modelKit.Name, "NOCASE"),
                    searchPattern,
                    "\\")
                || EF.Functions.Like(modelKit.ManufacturerCode, searchPattern, "\\")
                || (modelKit.Manufacturer != null
                    && EF.Functions.Like(modelKit.Manufacturer.Name, searchPattern, "\\")));
        }

        if (filter.ManufacturerId.HasValue)
        {
            query = query.Where(modelKit => modelKit.ManufacturerId == filter.ManufacturerId.Value);
        }

        if (filter.ScaleId.HasValue)
        {
            query = query.Where(modelKit => modelKit.ScaleId == filter.ScaleId.Value);
        }

        if (filter.OnlyWithoutScale)
            query = query.Where(modelKit => modelKit.ScaleId == null);

        if (filter.SellerId.HasValue)
        {
            query = query.Where(modelKit => modelKit.SellerId == filter.SellerId.Value);
        }

        if (filter.KitKindId.HasValue)
        {
            query = query.Where(modelKit => modelKit.KitKindId == filter.KitKindId.Value);
        }

        if (filter.OnlyWithoutKitKind)
            query = query.Where(modelKit => modelKit.KitKindId == null);

        if (filter.Status.HasValue)
        {
            query = query.Where(modelKit => modelKit.Status == filter.Status.Value);
        }

        if (filter.HasExternalUrl.HasValue)
        {
            query = filter.HasExternalUrl.Value
                ? query.Where(modelKit => modelKit.ExternalUrl != null && modelKit.ExternalUrl != string.Empty)
                : query.Where(modelKit => modelKit.ExternalUrl == null || modelKit.ExternalUrl == string.Empty);
        }

        return query;
    }

    private static string CreateContainsLikePattern(string value)
    {
        var builder = new StringBuilder("%");

        foreach (var character in value.Trim())
        {
            if (character is '%' or '_' or '\\')
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        builder.Append('%');

        return builder.ToString();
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
