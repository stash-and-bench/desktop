using Microsoft.EntityFrameworkCore;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using System.Linq.Expressions;
using System.Text;

namespace ModelKitManager.Infrastructure.Persistence;

public sealed class EfWorkshopStore : IWorkshopStore
{
    private static readonly Expression<Func<ToolConsumable, int>>
        RelationshipTypeSortOrder = relationship =>
            relationship.RelationshipType
                == ToolConsumableRelationshipType.Required
                ? 0
                : relationship.RelationshipType
                    == ToolConsumableRelationshipType.ReplacementPart
                    ? 1
                    : relationship.RelationshipType
                        == ToolConsumableRelationshipType.Recommended
                        ? 2
                        : 3;

    private readonly IDbContextFactory<ModelKitManagerDbContext> _dbContextFactory;

    public EfWorkshopStore(IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task<IReadOnlyList<ToolListItemDto>> ListToolItemsAsync(
        ToolListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var tools = dbContext.Tools.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(query.SearchText))
        {
            var pattern = CreateContainsLikePattern(query.SearchText.Trim());
            tools = tools.Where(tool =>
                EF.Functions.Like(
                    EF.Functions.Collate(tool.Name, "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(tool.Manufacturer != null
                        ? tool.Manufacturer.Name
                        : string.Empty, "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(tool.ProductCode ?? string.Empty, "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(tool.Description ?? string.Empty, "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(tool.Notes ?? string.Empty, "NOCASE"),
                    pattern,
                    "\\"));
        }

        if (query.CategoryId.HasValue)
        {
            tools = tools.Where(tool => tool.ToolCategoryId == query.CategoryId.Value);
        }

        if (query.ManufacturerId.HasValue)
        {
            tools = tools.Where(tool => tool.ManufacturerId == query.ManufacturerId.Value);
        }

        if (query.Status.HasValue)
        {
            tools = tools.Where(tool => tool.Status == query.Status.Value);
        }

        if (query.Condition.HasValue)
        {
            tools = tools.Where(tool => tool.Condition == query.Condition.Value);
        }

        if (query.StorageLocationId.HasValue)
        {
            tools = tools.Where(
                tool => tool.StorageLocationId == query.StorageLocationId.Value);
        }

        if (query.FavoritesOnly)
        {
            tools = tools.Where(tool => tool.IsFavorite);
        }

        if (query.ActiveOnly)
        {
            tools = tools.Where(tool =>
                tool.Status != ToolStatus.Retired
                && tool.Status != ToolStatus.Sold
                && tool.Status != ToolStatus.Discarded);
        }

        var candidates = tools.Select(tool => new
        {
            Tool = tool,
            LastMaintenanceDate = dbContext.ToolMaintenanceRecords
                .Where(record => record.ToolId == tool.Id)
                .OrderByDescending(record => record.MaintenanceDate)
                .ThenByDescending(record => record.Id)
                .Select(record => (DateOnly?)record.MaintenanceDate)
                .FirstOrDefault(),
            NextMaintenanceDate = dbContext.ToolMaintenanceRecords
                .Where(record => record.ToolId == tool.Id)
                .OrderByDescending(record => record.MaintenanceDate)
                .ThenByDescending(record => record.Id)
                .Select(record => record.NextMaintenanceDate)
                .FirstOrDefault()
        });

        var descending = query.SortDirection == SortDirection.Descending;
        var ordered = query.SortBy switch
        {
            ToolSortField.Category => descending
                ? candidates.OrderByDescending(item => item.Tool.ToolCategory!.Name)
                : candidates.OrderBy(item => item.Tool.ToolCategory!.Name),
            ToolSortField.Manufacturer => descending
                ? candidates.OrderBy(item => item.Tool.Manufacturer == null)
                    .ThenByDescending(item => item.Tool.Manufacturer!.Name)
                : candidates.OrderBy(item => item.Tool.Manufacturer == null)
                    .ThenBy(item => item.Tool.Manufacturer!.Name),
            ToolSortField.PurchaseDate => descending
                ? candidates.OrderBy(item => item.Tool.PurchaseDate == null)
                    .ThenByDescending(item => item.Tool.PurchaseDate)
                : candidates.OrderBy(item => item.Tool.PurchaseDate == null)
                    .ThenBy(item => item.Tool.PurchaseDate),
            ToolSortField.Status => descending
                ? candidates.OrderByDescending(item => item.Tool.Status)
                : candidates.OrderBy(item => item.Tool.Status),
            ToolSortField.Condition => descending
                ? candidates.OrderByDescending(item => item.Tool.Condition)
                : candidates.OrderBy(item => item.Tool.Condition),
            ToolSortField.NextMaintenanceDate => descending
                ? candidates.OrderBy(item => item.NextMaintenanceDate == null)
                    .ThenByDescending(item => item.NextMaintenanceDate)
                : candidates.OrderBy(item => item.NextMaintenanceDate == null)
                    .ThenBy(item => item.NextMaintenanceDate),
            _ => descending
                ? candidates.OrderByDescending(item => item.Tool.Name)
                : candidates.OrderBy(item => item.Tool.Name)
        };

        return await ordered
            .ThenBy(item => item.Tool.Name)
            .ThenBy(item => item.Tool.Id)
            .Select(item => new ToolListItemDto(
                item.Tool.Id,
                item.Tool.Name,
                item.Tool.ToolCategory!.Name,
                item.Tool.Manufacturer != null ? item.Tool.Manufacturer.Name : null,
                item.Tool.ProductCode,
                item.Tool.Quantity,
                item.Tool.Status,
                item.Tool.Condition,
                item.Tool.StorageLocation != null
                    ? item.Tool.StorageLocation.Name
                    : null,
                item.Tool.PurchaseDate,
                item.NextMaintenanceDate,
                item.Tool.IsFavorite,
                item.Tool.IsMaintenanceTrackingEnabled,
                ToolMaintenanceState.NoSchedule))
            .ToListAsync(cancellationToken);
    }

    public async Task<ToolDetailsDto?> GetToolDetailsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.Tools
            .AsNoTracking()
            .Where(tool => tool.Id == id)
            .Select(tool => new ToolDetailsDto(
                tool.Id,
                tool.Name,
                tool.ManufacturerId,
                tool.Manufacturer != null ? tool.Manufacturer.Name : null,
                tool.ProductCode,
                tool.ToolCategoryId,
                tool.ToolCategory!.Name,
                tool.Description,
                tool.Quantity,
                tool.Status,
                tool.Condition,
                tool.StorageLocationId,
                tool.StorageLocation != null ? tool.StorageLocation.Name : null,
                tool.PurchaseDate,
                tool.SellerId,
                tool.Seller != null ? tool.Seller.Name : null,
                tool.OriginalCostAmount,
                tool.OriginalCostCurrency,
                tool.CostUsd,
                tool.CostEur,
                tool.CostLocal,
                tool.LocalCurrencyCode,
                tool.ExchangeRateUpdatedAt,
                tool.ProductUrl,
                tool.SerialNumber,
                tool.WarrantyExpirationDate,
                ToolWarrantyState.Unknown,
                tool.IsFavorite,
                tool.IsMaintenanceTrackingEnabled,
                tool.Notes,
                dbContext.ToolMaintenanceRecords
                    .Where(record => record.ToolId == tool.Id)
                    .OrderByDescending(record => record.MaintenanceDate)
                    .ThenByDescending(record => record.Id)
                    .Select(record => (DateOnly?)record.MaintenanceDate)
                    .FirstOrDefault(),
                dbContext.ToolMaintenanceRecords
                    .Where(record => record.ToolId == tool.Id)
                    .OrderByDescending(record => record.MaintenanceDate)
                    .ThenByDescending(record => record.Id)
                    .Select(record => (MaintenanceType?)record.MaintenanceType)
                    .FirstOrDefault(),
                dbContext.ToolMaintenanceRecords
                    .Where(record => record.ToolId == tool.Id)
                    .OrderByDescending(record => record.MaintenanceDate)
                    .ThenByDescending(record => record.Id)
                    .Select(record => record.NextMaintenanceDate)
                    .FirstOrDefault(),
                ToolMaintenanceState.NoSchedule,
                tool.CreatedAt,
                tool.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> ToolCategoryIsReferencedAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.Tools
            .AsNoTracking()
            .AnyAsync(tool => tool.ToolCategoryId == categoryId, cancellationToken);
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
            .AsSplitQuery()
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

    public async Task<IReadOnlyList<ToolMaintenanceRecordDto>> ListMaintenanceHistoryAsync(
        int toolId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await ProjectMaintenanceRecords(
                dbContext.ToolMaintenanceRecords
                    .AsNoTracking()
                    .Where(record => record.ToolId == toolId)
                    .OrderByDescending(record => record.MaintenanceDate)
                    .ThenByDescending(record => record.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<ToolMaintenanceRecordDto?> GetMaintenanceRecordDetailsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await ProjectMaintenanceRecords(
                dbContext.ToolMaintenanceRecords
                    .AsNoTracking()
                    .Where(record => record.Id == id))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MaintenanceDueItemDto>> ListMaintenanceDueItemsAsync(
        MaintenanceDueQuery query,
        DateOnly today,
        DateOnly upcomingWindowEnd,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        // The active schedule is owned by the newest record by maintenance date,
        // with the greatest ID breaking same-date ties. Older schedules are stale.
        var records = dbContext.ToolMaintenanceRecords
            .AsNoTracking()
            .Where(record =>
                record.Id == dbContext.ToolMaintenanceRecords
                    .Where(candidate => candidate.ToolId == record.ToolId)
                    .OrderByDescending(candidate => candidate.MaintenanceDate)
                    .ThenByDescending(candidate => candidate.Id)
                    .Select(candidate => candidate.Id)
                    .First()
                && record.Tool!.IsMaintenanceTrackingEnabled
                && record.NextMaintenanceDate.HasValue
                && record.NextMaintenanceDate.Value <= upcomingWindowEnd);

        if (query.CategoryId.HasValue)
        {
            records = records.Where(
                record => record.Tool!.ToolCategoryId == query.CategoryId.Value);
        }

        if (query.MaintenanceType.HasValue)
        {
            records = records.Where(
                record => record.MaintenanceType == query.MaintenanceType.Value);
        }

        records = query.MaintenanceState switch
        {
            ToolMaintenanceState.Overdue => records.Where(
                record => record.NextMaintenanceDate < today),
            ToolMaintenanceState.DueToday => records.Where(
                record => record.NextMaintenanceDate == today),
            ToolMaintenanceState.Upcoming => records.Where(
                record => record.NextMaintenanceDate > today),
            ToolMaintenanceState.NotTracked or ToolMaintenanceState.NoSchedule =>
                records.Where(_ => false),
            _ => records
        };

        return await records
            .OrderBy(record => record.NextMaintenanceDate)
            .ThenBy(record => record.Tool!.Name)
            .ThenBy(record => record.ToolId)
            .Select(record => new MaintenanceDueItemDto(
                record.ToolId,
                record.Tool!.Name,
                record.Tool.ToolCategory!.Name,
                record.Tool.Status,
                record.MaintenanceDate,
                record.MaintenanceType,
                record.NextMaintenanceDate!.Value,
                ToolMaintenanceState.NoSchedule,
                0))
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

    public async Task<IReadOnlyList<ConsumableListItemDto>> ListConsumableItemsAsync(
        ConsumableListQuery query,
        DateOnly today,
        DateOnly expiringSoonWindowEnd,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var consumables = dbContext.Consumables.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(query.SearchText))
        {
            var pattern = CreateContainsLikePattern(query.SearchText.Trim());
            consumables = consumables.Where(consumable =>
                EF.Functions.Like(
                    EF.Functions.Collate(consumable.Name, "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(
                        consumable.Manufacturer != null
                            ? consumable.Manufacturer.Name
                            : string.Empty,
                        "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(
                        consumable.ProductCode ?? string.Empty,
                        "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(
                        consumable.Description ?? string.Empty,
                        "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(
                        consumable.Notes ?? string.Empty,
                        "NOCASE"),
                    pattern,
                    "\\"));
        }

        if (query.CategoryId.HasValue)
        {
            consumables = consumables.Where(
                consumable =>
                    consumable.ConsumableCategoryId == query.CategoryId.Value);
        }

        if (query.ManufacturerId.HasValue)
        {
            consumables = consumables.Where(
                consumable => consumable.ManufacturerId == query.ManufacturerId.Value);
        }

        if (query.TrackingMode.HasValue)
        {
            consumables = consumables.Where(
                consumable => consumable.TrackingMode == query.TrackingMode.Value);
        }

        if (query.StorageLocationId.HasValue)
        {
            consumables = consumables.Where(
                consumable =>
                    consumable.StorageLocationId == query.StorageLocationId.Value);
        }

        if (query.NeedsRestockOnly)
        {
            consumables = ApplyNeedsRestockFilter(consumables);
        }

        consumables = ApplyStockStateFilter(consumables, query.StockState);
        consumables = ApplyExpirationStateFilter(
            consumables,
            query.ExpirationState,
            today,
            expiringSoonWindowEnd);

        var descending = query.SortDirection == SortDirection.Descending;
        var ordered = query.SortBy switch
        {
            ConsumableSortField.Category => descending
                ? consumables.OrderByDescending(
                    consumable => consumable.ConsumableCategory!.Name)
                : consumables.OrderBy(
                    consumable => consumable.ConsumableCategory!.Name),
            ConsumableSortField.Manufacturer => descending
                ? consumables.OrderBy(consumable => consumable.Manufacturer == null)
                    .ThenByDescending(consumable => consumable.Manufacturer!.Name)
                : consumables.OrderBy(consumable => consumable.Manufacturer == null)
                    .ThenBy(consumable => consumable.Manufacturer!.Name),
            ConsumableSortField.StockStatus => OrderByStockState(
                consumables,
                descending),
            ConsumableSortField.ExpirationDate => descending
                ? consumables.OrderBy(consumable => consumable.ExpirationDate == null)
                    .ThenByDescending(consumable => consumable.ExpirationDate)
                : consumables.OrderBy(consumable => consumable.ExpirationDate == null)
                    .ThenBy(consumable => consumable.ExpirationDate),
            ConsumableSortField.PurchaseDate => descending
                ? consumables.OrderBy(consumable => consumable.PurchaseDate == null)
                    .ThenByDescending(consumable => consumable.PurchaseDate)
                : consumables.OrderBy(consumable => consumable.PurchaseDate == null)
                    .ThenBy(consumable => consumable.PurchaseDate),
            _ => descending
                ? consumables.OrderByDescending(consumable => consumable.Name)
                : consumables.OrderBy(consumable => consumable.Name)
        };

        return await ordered
            .ThenBy(consumable => consumable.Name)
            .ThenBy(consumable => consumable.Id)
            .Select(consumable => new ConsumableListItemDto(
                consumable.Id,
                consumable.Name,
                consumable.ConsumableCategory!.Name,
                consumable.Manufacturer != null
                    ? consumable.Manufacturer.Name
                    : null,
                consumable.ProductCode,
                consumable.TrackingMode,
                consumable.CurrentQuantity,
                consumable.QuantityUnit,
                consumable.ApproximateLevel,
                consumable.MinimumQuantity,
                consumable.TargetQuantity,
                ConsumableStockState.Unknown,
                consumable.StorageLocation != null
                    ? consumable.StorageLocation.Name
                    : null,
                consumable.ExpirationDate,
                ConsumableExpirationState.NoExpirationDate,
                consumable.PurchaseDate,
                consumable.Seller != null ? consumable.Seller.Name : null,
                consumable.ProductUrl,
                dbContext.ConsumablePhotos.Any(
                    photo => photo.ConsumableId == consumable.Id)))
            .ToListAsync(cancellationToken);
    }

    public async Task<ConsumableDetailsDto?> GetConsumableDetailsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.Consumables
            .AsNoTracking()
            .Where(consumable => consumable.Id == id)
            .Select(consumable => new ConsumableDetailsDto(
                consumable.Id,
                consumable.Name,
                consumable.ManufacturerId,
                consumable.Manufacturer != null
                    ? consumable.Manufacturer.Name
                    : null,
                consumable.ProductCode,
                consumable.ConsumableCategoryId,
                consumable.ConsumableCategory!.Name,
                consumable.Description,
                consumable.TrackingMode,
                consumable.CurrentQuantity,
                consumable.QuantityUnit,
                consumable.ApproximateLevel,
                consumable.MinimumQuantity,
                consumable.TargetQuantity,
                consumable.PackageSize,
                consumable.StorageLocationId,
                consumable.StorageLocation != null
                    ? consumable.StorageLocation.Name
                    : null,
                consumable.SellerId,
                consumable.Seller != null ? consumable.Seller.Name : null,
                consumable.OriginalCostAmount,
                consumable.OriginalCostCurrency,
                consumable.CostUsd,
                consumable.CostEur,
                consumable.CostLocal,
                consumable.LocalCurrencyCode,
                consumable.ExchangeRateUpdatedAt,
                consumable.ProductUrl,
                consumable.PurchaseDate,
                consumable.OpenedDate,
                consumable.ExpirationDate,
                consumable.Notes,
                ConsumableStockState.Unknown,
                ConsumableExpirationState.NoExpirationDate,
                consumable.CreatedAt,
                consumable.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> ConsumableCategoryIsReferencedAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.Consumables
            .AsNoTracking()
            .AnyAsync(
                consumable => consumable.ConsumableCategoryId == categoryId,
                cancellationToken);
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
        return await AddConsumableAsync(
            consumable,
            photo: null,
            cancellationToken);
    }

    public async Task<Consumable> AddConsumableAsync(
        Consumable consumable,
        ProcessedConsumablePhoto? photo,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consumable);
        if (photo is not null)
        {
            ProcessedConsumablePhotoValidator.Validate(photo);
        }

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = CreateConsumable(consumable);
        if (photo is not null)
        {
            entity.Photo = CreateConsumablePhoto(photo);
        }

        dbContext.Consumables.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await WithConsumableLookups(dbContext.Consumables.AsNoTracking())
            .SingleAsync(consumable => consumable.Id == entity.Id, cancellationToken);
    }

    public async Task<bool> UpdateConsumableAsync(
        Consumable consumable,
        CancellationToken cancellationToken = default)
    {
        return await UpdateConsumableAsync(
            consumable,
            ConsumablePhotoChange.Unchanged,
            cancellationToken);
    }

    public async Task<bool> UpdateConsumableAsync(
        Consumable consumable,
        ConsumablePhotoChange photoChange,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consumable);
        ArgumentNullException.ThrowIfNull(photoChange);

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
        await ApplyConsumablePhotoChangeAsync(
            dbContext,
            entity.Id,
            photoChange,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> TryUpdateConsumableStockAsync(
        Consumable expected,
        Consumable updated,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        // Include every scalar from the validated snapshot, even with a fixed clock.
        // Decimal arithmetic stays in .NET: quantities are stored as SQLite TEXT.
        var affected = await dbContext.Consumables.Where(item =>
                item.Id == expected.Id
                && item.Name == expected.Name
                && item.ManufacturerId == expected.ManufacturerId
                && item.ProductCode == expected.ProductCode
                && item.ConsumableCategoryId == expected.ConsumableCategoryId
                && item.Description == expected.Description
                && item.TrackingMode == expected.TrackingMode
                && item.CurrentQuantity == expected.CurrentQuantity
                && item.QuantityUnit == expected.QuantityUnit
                && item.ApproximateLevel == expected.ApproximateLevel
                && item.MinimumQuantity == expected.MinimumQuantity
                && item.TargetQuantity == expected.TargetQuantity
                && item.PackageSize == expected.PackageSize
                && item.StorageLocationId == expected.StorageLocationId
                && item.SellerId == expected.SellerId
                && item.OriginalCostAmount == expected.OriginalCostAmount
                && item.OriginalCostCurrency == expected.OriginalCostCurrency
                && item.CostUsd == expected.CostUsd
                && item.CostEur == expected.CostEur
                && item.CostLocal == expected.CostLocal
                && item.LocalCurrencyCode == expected.LocalCurrencyCode
                && item.ExchangeRateUpdatedAt == expected.ExchangeRateUpdatedAt
                && item.ProductUrl == expected.ProductUrl
                && item.PurchaseDate == expected.PurchaseDate
                && item.OpenedDate == expected.OpenedDate
                && item.ExpirationDate == expected.ExpirationDate
                && item.Notes == expected.Notes
                && item.CreatedAt == expected.CreatedAt
                && item.UpdatedAt == expected.UpdatedAt)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.CurrentQuantity, updated.CurrentQuantity)
                .SetProperty(item => item.ApproximateLevel, updated.ApproximateLevel)
                .SetProperty(item => item.UpdatedAt, updated.UpdatedAt), cancellationToken);
        return affected == 1;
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

    public async Task<IReadOnlyList<ToolConsumableRelationshipDto>>
        ListToolConsumableRelationshipsForToolAsync(
            int toolId,
            CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await ProjectToolConsumableRelationships(
                dbContext.ToolConsumables
                    .AsNoTracking()
                    .Where(relationship => relationship.ToolId == toolId)
                    .OrderBy(RelationshipTypeSortOrder)
                    .ThenBy(relationship => relationship.Consumable!.Name)
                    .ThenBy(relationship => relationship.ConsumableId))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ToolConsumableRelationshipDto>>
        ListToolConsumableRelationshipsForConsumableAsync(
            int consumableId,
            CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await ProjectToolConsumableRelationships(
                dbContext.ToolConsumables
                    .AsNoTracking()
                    .Where(
                        relationship =>
                            relationship.ConsumableId == consumableId)
                    .OrderBy(RelationshipTypeSortOrder)
                    .ThenBy(relationship => relationship.Tool!.Name)
                    .ThenBy(relationship => relationship.ToolId))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ConsumableRelationshipCandidateDto>>
        SearchConsumableRelationshipCandidatesAsync(
            int toolId,
            ToolConsumableRelationshipType relationshipType,
            string? searchText,
            int maximumResults,
            CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var consumables = dbContext.Consumables
            .AsNoTracking()
            .Where(consumable =>
                !dbContext.ToolConsumables.Any(relationship =>
                    relationship.ToolId == toolId
                    && relationship.ConsumableId == consumable.Id
                    && relationship.RelationshipType == relationshipType));

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var pattern = CreateContainsLikePattern(searchText.Trim());
            consumables = consumables.Where(consumable =>
                EF.Functions.Like(
                    EF.Functions.Collate(consumable.Name, "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(
                        consumable.Manufacturer != null
                            ? consumable.Manufacturer.Name
                            : string.Empty,
                        "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(
                        consumable.ProductCode ?? string.Empty,
                        "NOCASE"),
                    pattern,
                    "\\"));
        }

        return await consumables
            .OrderBy(consumable => consumable.Name)
            .ThenBy(consumable => consumable.Id)
            .Take(maximumResults)
            .Select(consumable => new ConsumableRelationshipCandidateDto(
                consumable.Id,
                consumable.Name,
                consumable.Manufacturer != null
                    ? consumable.Manufacturer.Name
                    : null,
                consumable.ProductCode,
                consumable.TrackingMode,
                consumable.CurrentQuantity,
                consumable.QuantityUnit,
                consumable.ApproximateLevel,
                consumable.MinimumQuantity,
                ConsumableStockState.Unknown,
                consumable.StorageLocation != null
                    ? consumable.StorageLocation.Name
                    : null))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ToolRelationshipCandidateDto>>
        SearchToolRelationshipCandidatesAsync(
            int consumableId,
            ToolConsumableRelationshipType relationshipType,
            string? searchText,
            int maximumResults,
            CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var tools = dbContext.Tools
            .AsNoTracking()
            .Where(tool =>
                !dbContext.ToolConsumables.Any(relationship =>
                    relationship.ToolId == tool.Id
                    && relationship.ConsumableId == consumableId
                    && relationship.RelationshipType == relationshipType));

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var pattern = CreateContainsLikePattern(searchText.Trim());
            tools = tools.Where(tool =>
                EF.Functions.Like(
                    EF.Functions.Collate(tool.Name, "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(
                        tool.Manufacturer != null
                            ? tool.Manufacturer.Name
                            : string.Empty,
                        "NOCASE"),
                    pattern,
                    "\\")
                || EF.Functions.Like(
                    EF.Functions.Collate(
                        tool.ProductCode ?? string.Empty,
                        "NOCASE"),
                    pattern,
                    "\\"));
        }

        return await tools
            .OrderBy(tool => tool.Name)
            .ThenBy(tool => tool.Id)
            .Take(maximumResults)
            .Select(tool => new ToolRelationshipCandidateDto(
                tool.Id,
                tool.Name,
                tool.ToolCategory!.Name,
                tool.Manufacturer != null ? tool.Manufacturer.Name : null,
                tool.ProductCode,
                tool.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task<ToolConsumable?> UpdateToolConsumableAsync(
        int toolId,
        int consumableId,
        ToolConsumableRelationshipType originalRelationshipType,
        ToolConsumable toolConsumable,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(toolConsumable);

        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var entity = await dbContext.ToolConsumables.SingleOrDefaultAsync(
            relationship => relationship.ToolId == toolId
                && relationship.ConsumableId == consumableId
                && relationship.RelationshipType == originalRelationshipType,
            cancellationToken);
        if (entity is null)
        {
            return null;
        }

        if (entity.RelationshipType == toolConsumable.RelationshipType)
        {
            entity.Notes = toolConsumable.Notes;
        }
        else
        {
            var replacement = new ToolConsumable
            {
                ToolId = entity.ToolId,
                ConsumableId = entity.ConsumableId,
                RelationshipType = toolConsumable.RelationshipType,
                Notes = toolConsumable.Notes,
                CreatedAt = entity.CreatedAt
            };

            dbContext.ToolConsumables.Remove(entity);
            dbContext.ToolConsumables.Add(replacement);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await dbContext.ToolConsumables
            .AsNoTracking()
            .Include(relationship => relationship.Tool)
            .Include(relationship => relationship.Consumable)
            .SingleAsync(
                relationship => relationship.ToolId == toolId
                    && relationship.ConsumableId == consumableId
                    && relationship.RelationshipType
                        == toolConsumable.RelationshipType,
                cancellationToken);
    }

    public async Task<int> CountRelatedConsumablesForToolAsync(
        int toolId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ToolConsumables
            .AsNoTracking()
            .Where(relationship => relationship.ToolId == toolId)
            .Select(relationship => relationship.ConsumableId)
            .Distinct()
            .CountAsync(cancellationToken);
    }

    public async Task<int> CountRelatedToolsForConsumableAsync(
        int consumableId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        return await dbContext.ToolConsumables
            .AsNoTracking()
            .Where(relationship => relationship.ConsumableId == consumableId)
            .Select(relationship => relationship.ToolId)
            .Distinct()
            .CountAsync(cancellationToken);
    }

    private static IQueryable<Tool> WithToolLookups(IQueryable<Tool> query)
    {
        return query
            .Include(tool => tool.Manufacturer)
            .Include(tool => tool.ToolCategory)
            .Include(tool => tool.StorageLocation)
            .Include(tool => tool.Seller);
    }

    private static IQueryable<ToolMaintenanceRecordDto> ProjectMaintenanceRecords(
        IQueryable<ToolMaintenanceRecord> records)
    {
        return records.Select(record => new ToolMaintenanceRecordDto(
            record.Id,
            record.ToolId,
            record.Tool!.Name,
            record.MaintenanceDate,
            record.MaintenanceType,
            record.Description,
            record.PartsReplaced,
            record.OriginalCostAmount,
            record.OriginalCostCurrency,
            record.CostUsd,
            record.CostEur,
            record.CostLocal,
            record.LocalCurrencyCode,
            record.ExchangeRateUpdatedAt,
            record.PerformedBy,
            record.NextMaintenanceDate,
            record.Notes,
            record.CreatedAt,
            record.UpdatedAt));
    }

    private static IQueryable<ToolConsumableRelationshipDto>
        ProjectToolConsumableRelationships(
            IQueryable<ToolConsumable> relationships)
    {
        return relationships.Select(relationship =>
            new ToolConsumableRelationshipDto(
                relationship.ToolId,
                relationship.Tool!.Name,
                relationship.Tool.ToolCategory!.Name,
                relationship.Tool.Manufacturer != null
                    ? relationship.Tool.Manufacturer.Name
                    : null,
                relationship.Tool.Status,
                relationship.ConsumableId,
                relationship.Consumable!.Name,
                relationship.Consumable.Manufacturer != null
                    ? relationship.Consumable.Manufacturer.Name
                    : null,
                relationship.Consumable.ProductCode,
                relationship.Consumable.TrackingMode,
                relationship.Consumable.CurrentQuantity,
                relationship.Consumable.QuantityUnit,
                relationship.Consumable.ApproximateLevel,
                relationship.Consumable.MinimumQuantity,
                ConsumableStockState.Unknown,
                relationship.Consumable.StorageLocation != null
                    ? relationship.Consumable.StorageLocation.Name
                    : null,
                relationship.RelationshipType,
                relationship.Notes,
                relationship.CreatedAt));
    }

    private static string CreateContainsLikePattern(string value)
    {
        var escaped = new StringBuilder(value.Length);

        foreach (var character in value)
        {
            if (character is '%' or '_' or '\\')
            {
                escaped.Append('\\');
            }

            escaped.Append(character);
        }

        return $"%{escaped}%";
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

    private static IQueryable<Consumable> ApplyStockStateFilter(
        IQueryable<Consumable> consumables,
        ConsumableStockState? stockState)
    {
        return stockState switch
        {
            ConsumableStockState.NotTracked => consumables.Where(
                consumable =>
                    consumable.TrackingMode == ConsumableTrackingMode.NotTracked),
            ConsumableStockState.OutOfStock => consumables.Where(
                consumable =>
                    consumable.TrackingMode == ConsumableTrackingMode.ExactQuantity
                        && consumable.CurrentQuantity == 0
                    || consumable.TrackingMode
                        == ConsumableTrackingMode.ApproximateLevel
                        && consumable.ApproximateLevel
                        == ConsumableApproximateLevel.Empty),
            ConsumableStockState.LowStock => consumables.Where(
                consumable =>
                    consumable.TrackingMode == ConsumableTrackingMode.ExactQuantity
                        && consumable.CurrentQuantity > 0
                        && consumable.MinimumQuantity.HasValue
                        && consumable.CurrentQuantity
                        < consumable.MinimumQuantity
                    || consumable.TrackingMode
                        == ConsumableTrackingMode.ApproximateLevel
                        && consumable.ApproximateLevel
                        == ConsumableApproximateLevel.Low),
            ConsumableStockState.InStock => consumables.Where(
                consumable =>
                    consumable.TrackingMode == ConsumableTrackingMode.ExactQuantity
                        && consumable.CurrentQuantity > 0
                        && (!consumable.MinimumQuantity.HasValue
                            || consumable.CurrentQuantity
                            >= consumable.MinimumQuantity)
                    || consumable.TrackingMode
                        == ConsumableTrackingMode.ApproximateLevel
                        && (consumable.ApproximateLevel
                                == ConsumableApproximateLevel.Full
                            || consumable.ApproximateLevel
                                == ConsumableApproximateLevel.High
                            || consumable.ApproximateLevel
                                == ConsumableApproximateLevel.Half)),
            ConsumableStockState.Unknown => consumables.Where(
                consumable =>
                    consumable.TrackingMode == ConsumableTrackingMode.ExactQuantity
                        && (!consumable.CurrentQuantity.HasValue
                            || consumable.CurrentQuantity < 0)
                    || consumable.TrackingMode
                        == ConsumableTrackingMode.ApproximateLevel
                        && (!consumable.ApproximateLevel.HasValue
                            || consumable.ApproximateLevel
                                == ConsumableApproximateLevel.Unknown)),
            _ => consumables
        };
    }

    private static IQueryable<Consumable> ApplyNeedsRestockFilter(
        IQueryable<Consumable> consumables)
    {
        return consumables.Where(
            consumable =>
                consumable.TrackingMode == ConsumableTrackingMode.ExactQuantity
                    && (consumable.CurrentQuantity == 0
                        || consumable.CurrentQuantity > 0
                            && consumable.MinimumQuantity.HasValue
                            && consumable.CurrentQuantity
                            < consumable.MinimumQuantity)
                || consumable.TrackingMode
                    == ConsumableTrackingMode.ApproximateLevel
                    && (consumable.ApproximateLevel
                            == ConsumableApproximateLevel.Empty
                        || consumable.ApproximateLevel
                            == ConsumableApproximateLevel.Low));
    }

    private static IQueryable<Consumable> ApplyExpirationStateFilter(
        IQueryable<Consumable> consumables,
        ConsumableExpirationState? expirationState,
        DateOnly today,
        DateOnly expiringSoonWindowEnd)
    {
        return expirationState switch
        {
            ConsumableExpirationState.NoExpirationDate => consumables.Where(
                consumable => !consumable.ExpirationDate.HasValue),
            ConsumableExpirationState.Expired => consumables.Where(
                consumable => consumable.ExpirationDate < today),
            ConsumableExpirationState.ExpiringSoon => consumables.Where(
                consumable => consumable.ExpirationDate >= today
                    && consumable.ExpirationDate <= expiringSoonWindowEnd),
            ConsumableExpirationState.Valid => consumables.Where(
                consumable => consumable.ExpirationDate > expiringSoonWindowEnd),
            _ => consumables
        };
    }

    private static IOrderedQueryable<Consumable> OrderByStockState(
        IQueryable<Consumable> consumables,
        bool descending)
    {
        return descending
            ? consumables.OrderByDescending(consumable =>
                consumable.TrackingMode == ConsumableTrackingMode.ExactQuantity
                    ? !consumable.CurrentQuantity.HasValue
                        || consumable.CurrentQuantity < 0
                        ? 2
                        : consumable.CurrentQuantity == 0
                            ? 0
                            : consumable.MinimumQuantity.HasValue
                                && consumable.CurrentQuantity
                                < consumable.MinimumQuantity
                                ? 1
                                : 3
                    : consumable.TrackingMode
                        == ConsumableTrackingMode.ApproximateLevel
                        ? !consumable.ApproximateLevel.HasValue
                            || consumable.ApproximateLevel
                            == ConsumableApproximateLevel.Unknown
                            ? 2
                            : consumable.ApproximateLevel
                                == ConsumableApproximateLevel.Empty
                                ? 0
                                : consumable.ApproximateLevel
                                    == ConsumableApproximateLevel.Low
                                    ? 1
                                    : 3
                        : 4)
            : consumables.OrderBy(consumable =>
                consumable.TrackingMode == ConsumableTrackingMode.ExactQuantity
                    ? !consumable.CurrentQuantity.HasValue
                        || consumable.CurrentQuantity < 0
                        ? 2
                        : consumable.CurrentQuantity == 0
                            ? 0
                            : consumable.MinimumQuantity.HasValue
                                && consumable.CurrentQuantity
                                < consumable.MinimumQuantity
                                ? 1
                                : 3
                    : consumable.TrackingMode
                        == ConsumableTrackingMode.ApproximateLevel
                        ? !consumable.ApproximateLevel.HasValue
                            || consumable.ApproximateLevel
                            == ConsumableApproximateLevel.Unknown
                            ? 2
                            : consumable.ApproximateLevel
                                == ConsumableApproximateLevel.Empty
                                ? 0
                                : consumable.ApproximateLevel
                                    == ConsumableApproximateLevel.Low
                                    ? 1
                                    : 3
                        : 4);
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

    private static async Task ApplyConsumablePhotoChangeAsync(
        ModelKitManagerDbContext dbContext,
        int consumableId,
        ConsumablePhotoChange photoChange,
        CancellationToken cancellationToken)
    {
        if (photoChange.Kind == ConsumablePhotoChangeKind.Unchanged)
        {
            return;
        }

        var existingPhoto = await dbContext.ConsumablePhotos
            .SingleOrDefaultAsync(
                photo => photo.ConsumableId == consumableId,
                cancellationToken);

        if (photoChange.Kind == ConsumablePhotoChangeKind.Remove)
        {
            if (existingPhoto is not null)
            {
                dbContext.ConsumablePhotos.Remove(existingPhoto);
            }

            return;
        }

        var processedPhoto = photoChange.Photo
            ?? throw new InvalidOperationException(
                "A replacement photo is required for a replace operation.");
        ProcessedConsumablePhotoValidator.Validate(processedPhoto);

        if (existingPhoto is null)
        {
            existingPhoto = CreateConsumablePhoto(processedPhoto);
            existingPhoto.ConsumableId = consumableId;
            dbContext.ConsumablePhotos.Add(existingPhoto);
            return;
        }

        ApplyConsumablePhotoValues(existingPhoto, processedPhoto);
    }

    private static ConsumablePhoto CreateConsumablePhoto(
        ProcessedConsumablePhoto source)
    {
        var target = new ConsumablePhoto();
        ApplyConsumablePhotoValues(target, source);
        return target;
    }

    private static void ApplyConsumablePhotoValues(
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
