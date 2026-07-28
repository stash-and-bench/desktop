using Microsoft.EntityFrameworkCore;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class EfWorkshopStore : IWorkshopStore
{
    private readonly IDbContextFactory<ModelKitManagerDbContext> _dbContextFactory;

    public EfWorkshopStore(IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task<IReadOnlyList<Tool>> ListToolsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await WithToolLookups(dbContext.Tools.AsNoTracking())
            .OrderBy(tool => tool.Name)
            .ThenBy(tool => tool.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<Tool?> GetToolAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await WithToolLookups(dbContext.Tools.AsNoTracking())
            .Include(tool => tool.MaintenanceRecords)
            .Include(tool => tool.ToolConsumables)
                .ThenInclude(toolConsumable => toolConsumable.Consumable)
            .SingleOrDefaultAsync(tool => tool.Id == id, cancellationToken);
    }

    public async Task<bool> ToolExistsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.Tools
            .AsNoTracking()
            .AnyAsync(tool => tool.Id == id, cancellationToken);
    }

    public async Task<Tool> AddToolAsync(
        Tool tool,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tool);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = CreateTool(tool);
        dbContext.Tools.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await WithToolLookups(dbContext.Tools.AsNoTracking())
            .SingleAsync(tool => tool.Id == entity.Id, cancellationToken);
    }

    public async Task<bool> UpdateToolAsync(
        Tool tool,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tool);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.Tools
            .SingleOrDefaultAsync(existing => existing.Id == tool.Id, cancellationToken);
        if (entity is null)
        {
            return false;
        }

        ApplyToolValues(entity, tool);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> DeleteToolAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.Tools
            .SingleOrDefaultAsync(tool => tool.Id == id, cancellationToken);
        if (entity is null)
        {
            return false;
        }

        dbContext.Tools.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<IReadOnlyList<ToolMaintenanceRecord>> ListMaintenanceRecordsAsync(
        int toolId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ToolMaintenanceRecords
            .AsNoTracking()
            .Where(record => record.ToolId == toolId)
            .OrderByDescending(record => record.MaintenanceDate)
            .ThenByDescending(record => record.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<ToolMaintenanceRecord?> GetMaintenanceRecordAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ToolMaintenanceRecords
            .AsNoTracking()
            .Include(record => record.Tool)
            .SingleOrDefaultAsync(record => record.Id == id, cancellationToken);
    }

    public async Task<ToolMaintenanceRecord> AddMaintenanceRecordAsync(
        ToolMaintenanceRecord maintenanceRecord,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(maintenanceRecord);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = CreateMaintenanceRecord(maintenanceRecord);
        dbContext.ToolMaintenanceRecords.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await dbContext.ToolMaintenanceRecords
            .AsNoTracking()
            .Include(record => record.Tool)
            .SingleAsync(record => record.Id == entity.Id, cancellationToken);
    }

    public async Task<bool> UpdateMaintenanceRecordAsync(
        ToolMaintenanceRecord maintenanceRecord,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(maintenanceRecord);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.ToolMaintenanceRecords
            .SingleOrDefaultAsync(
                existing => existing.Id == maintenanceRecord.Id,
                cancellationToken);
        if (entity is null)
        {
            return false;
        }

        ApplyMaintenanceRecordValues(entity, maintenanceRecord);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> DeleteMaintenanceRecordAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.ToolMaintenanceRecords
            .SingleOrDefaultAsync(record => record.Id == id, cancellationToken);
        if (entity is null)
        {
            return false;
        }

        dbContext.ToolMaintenanceRecords.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<IReadOnlyList<Consumable>> ListConsumablesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await WithConsumableLookups(dbContext.Consumables.AsNoTracking())
            .OrderBy(consumable => consumable.Name)
            .ThenBy(consumable => consumable.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<Consumable?> GetConsumableAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await WithConsumableLookups(dbContext.Consumables.AsNoTracking())
            .Include(consumable => consumable.ToolConsumables)
                .ThenInclude(toolConsumable => toolConsumable.Tool)
            .SingleOrDefaultAsync(consumable => consumable.Id == id, cancellationToken);
    }

    public async Task<bool> ConsumableExistsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.Consumables
            .AsNoTracking()
            .AnyAsync(consumable => consumable.Id == id, cancellationToken);
    }

    public async Task<Consumable> AddConsumableAsync(
        Consumable consumable,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consumable);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = CreateConsumable(consumable);
        dbContext.Consumables.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await WithConsumableLookups(dbContext.Consumables.AsNoTracking())
            .SingleAsync(consumable => consumable.Id == entity.Id, cancellationToken);
    }

    public async Task<bool> UpdateConsumableAsync(
        Consumable consumable,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consumable);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.Consumables
            .SingleOrDefaultAsync(
                existing => existing.Id == consumable.Id,
                cancellationToken);
        if (entity is null)
        {
            return false;
        }

        ApplyConsumableValues(entity, consumable);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> DeleteConsumableAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.Consumables
            .SingleOrDefaultAsync(consumable => consumable.Id == id, cancellationToken);
        if (entity is null)
        {
            return false;
        }

        dbContext.Consumables.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<IReadOnlyList<ToolConsumable>> ListToolConsumablesAsync(
        int toolId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ToolConsumables
            .AsNoTracking()
            .Where(toolConsumable => toolConsumable.ToolId == toolId)
            .Include(toolConsumable => toolConsumable.Consumable)
            .OrderBy(toolConsumable => toolConsumable.Consumable!.Name)
            .ThenBy(toolConsumable => toolConsumable.RelationshipType)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ToolConsumableExistsAsync(
        int toolId,
        int consumableId,
        ToolConsumableRelationshipType relationshipType,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ToolConsumables
            .AsNoTracking()
            .AnyAsync(
                relationship => relationship.ToolId == toolId
                    && relationship.ConsumableId == consumableId
                    && relationship.RelationshipType == relationshipType,
                cancellationToken);
    }

    public async Task<ToolConsumable> AddToolConsumableAsync(
        ToolConsumable toolConsumable,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(toolConsumable);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = new ToolConsumable
        {
            ToolId = toolConsumable.ToolId,
            ConsumableId = toolConsumable.ConsumableId,
            RelationshipType = toolConsumable.RelationshipType,
            Notes = toolConsumable.Notes
        };

        dbContext.ToolConsumables.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await dbContext.ToolConsumables
            .AsNoTracking()
            .Include(relationship => relationship.Tool)
            .Include(relationship => relationship.Consumable)
            .SingleAsync(
                relationship => relationship.ToolId == entity.ToolId
                    && relationship.ConsumableId == entity.ConsumableId
                    && relationship.RelationshipType == entity.RelationshipType,
                cancellationToken);
    }

    public async Task<bool> DeleteToolConsumableAsync(
        int toolId,
        int consumableId,
        ToolConsumableRelationshipType relationshipType,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.ToolConsumables.SingleOrDefaultAsync(
            relationship => relationship.ToolId == toolId
                && relationship.ConsumableId == consumableId
                && relationship.RelationshipType == relationshipType,
            cancellationToken);
        if (entity is null)
        {
            return false;
        }

        dbContext.ToolConsumables.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    private static IQueryable<Tool> WithToolLookups(IQueryable<Tool> query)
    {
        return query
            .Include(tool => tool.Manufacturer)
            .Include(tool => tool.ToolCategory)
            .Include(tool => tool.StorageLocation)
            .Include(tool => tool.Seller);
    }

    private static IQueryable<Consumable> WithConsumableLookups(
        IQueryable<Consumable> query)
    {
        return query
            .Include(consumable => consumable.Manufacturer)
            .Include(consumable => consumable.ConsumableCategory)
            .Include(consumable => consumable.StorageLocation)
            .Include(consumable => consumable.Seller);
    }

    private static Tool CreateTool(Tool source)
    {
        var target = new Tool();
        ApplyToolValues(target, source);
        return target;
    }

    private static void ApplyToolValues(Tool target, Tool source)
    {
        target.Name = source.Name;
        target.ManufacturerId = source.ManufacturerId;
        target.ProductCode = source.ProductCode;
        target.ToolCategoryId = source.ToolCategoryId;
        target.Description = source.Description;
        target.Quantity = source.Quantity;
        target.Status = source.Status;
        target.Condition = source.Condition;
        target.StorageLocationId = source.StorageLocationId;
        target.PurchaseDate = source.PurchaseDate;
        target.SellerId = source.SellerId;
        target.OriginalCostAmount = source.OriginalCostAmount;
        target.OriginalCostCurrency = source.OriginalCostCurrency;
        target.CostUsd = source.CostUsd;
        target.CostEur = source.CostEur;
        target.CostLocal = source.CostLocal;
        target.LocalCurrencyCode = source.LocalCurrencyCode;
        target.ExchangeRateUpdatedAt = source.ExchangeRateUpdatedAt;
        target.ProductUrl = source.ProductUrl;
        target.SerialNumber = source.SerialNumber;
        target.WarrantyExpirationDate = source.WarrantyExpirationDate;
        target.IsFavorite = source.IsFavorite;
        target.IsMaintenanceTrackingEnabled = source.IsMaintenanceTrackingEnabled;
        target.Notes = source.Notes;
    }

    private static ToolMaintenanceRecord CreateMaintenanceRecord(
        ToolMaintenanceRecord source)
    {
        var target = new ToolMaintenanceRecord();
        ApplyMaintenanceRecordValues(target, source);
        return target;
    }

    private static void ApplyMaintenanceRecordValues(
        ToolMaintenanceRecord target,
        ToolMaintenanceRecord source)
    {
        target.ToolId = source.ToolId;
        target.MaintenanceDate = source.MaintenanceDate;
        target.MaintenanceType = source.MaintenanceType;
        target.Description = source.Description;
        target.PartsReplaced = source.PartsReplaced;
        target.OriginalCostAmount = source.OriginalCostAmount;
        target.OriginalCostCurrency = source.OriginalCostCurrency;
        target.CostUsd = source.CostUsd;
        target.CostEur = source.CostEur;
        target.CostLocal = source.CostLocal;
        target.LocalCurrencyCode = source.LocalCurrencyCode;
        target.ExchangeRateUpdatedAt = source.ExchangeRateUpdatedAt;
        target.PerformedBy = source.PerformedBy;
        target.NextMaintenanceDate = source.NextMaintenanceDate;
        target.Notes = source.Notes;
    }

    private static Consumable CreateConsumable(Consumable source)
    {
        var target = new Consumable();
        ApplyConsumableValues(target, source);
        return target;
    }

    private static void ApplyConsumableValues(Consumable target, Consumable source)
    {
        target.Name = source.Name;
        target.ManufacturerId = source.ManufacturerId;
        target.ProductCode = source.ProductCode;
        target.ConsumableCategoryId = source.ConsumableCategoryId;
        target.Description = source.Description;
        target.TrackingMode = source.TrackingMode;
        target.CurrentQuantity = source.CurrentQuantity;
        target.QuantityUnit = source.QuantityUnit;
        target.ApproximateLevel = source.ApproximateLevel;
        target.MinimumQuantity = source.MinimumQuantity;
        target.TargetQuantity = source.TargetQuantity;
        target.PackageSize = source.PackageSize;
        target.StorageLocationId = source.StorageLocationId;
        target.SellerId = source.SellerId;
        target.OriginalCostAmount = source.OriginalCostAmount;
        target.OriginalCostCurrency = source.OriginalCostCurrency;
        target.CostUsd = source.CostUsd;
        target.CostEur = source.CostEur;
        target.CostLocal = source.CostLocal;
        target.LocalCurrencyCode = source.LocalCurrencyCode;
        target.ExchangeRateUpdatedAt = source.ExchangeRateUpdatedAt;
        target.ProductUrl = source.ProductUrl;
        target.PurchaseDate = source.PurchaseDate;
        target.OpenedDate = source.OpenedDate;
        target.ExpirationDate = source.ExpirationDate;
        target.Notes = source.Notes;
    }
}
