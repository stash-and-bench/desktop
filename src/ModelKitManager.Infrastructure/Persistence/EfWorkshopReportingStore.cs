using Microsoft.EntityFrameworkCore;
using ModelKitManager.Application.Export;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Entities;

namespace ModelKitManager.Infrastructure.Persistence;

internal sealed class EfWorkshopReportingStore : IWorkshopReportingStore
{
    private readonly IDbContextFactory<ModelKitManagerDbContext> _dbContextFactory;

    public EfWorkshopReportingStore(
        IDbContextFactory<ModelKitManagerDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task<WorkshopSummarySnapshot> GetSummarySnapshotAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var tools = await dbContext.Tools
            .AsNoTracking()
            .Select(tool => new WorkshopToolSummaryItem
            {
                Status = tool.Status,
                IsMaintenanceTrackingEnabled =
                    tool.IsMaintenanceTrackingEnabled,
                NextMaintenanceDate = dbContext.ToolMaintenanceRecords
                    .Where(record => record.ToolId == tool.Id)
                    .OrderByDescending(record => record.MaintenanceDate)
                    .ThenByDescending(record => record.Id)
                    .Select(record => record.NextMaintenanceDate)
                    .FirstOrDefault()
            })
            .ToArrayAsync(cancellationToken);

        var consumables = await dbContext.Consumables
            .AsNoTracking()
            .Select(consumable => new WorkshopConsumableSummaryItem
            {
                TrackingMode = consumable.TrackingMode,
                CurrentQuantity = consumable.CurrentQuantity,
                MinimumQuantity = consumable.MinimumQuantity,
                ApproximateLevel = consumable.ApproximateLevel,
                ExpirationDate = consumable.ExpirationDate
            })
            .ToArrayAsync(cancellationToken);

        return new WorkshopSummarySnapshot
        {
            Tools = tools,
            Consumables = consumables
        };
    }

    public async Task<WorkshopExportData> GetExportDataAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext =
            await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var tools = await dbContext.Tools
            .AsNoTracking()
            .OrderBy(tool => tool.Name)
            .ThenBy(tool => tool.Id)
            .Select(tool => new ToolExportRow
            {
                Id = tool.Id,
                Name = tool.Name,
                Category = tool.ToolCategory!.Name,
                Manufacturer = tool.Manufacturer == null
                    ? null
                    : tool.Manufacturer.Name,
                ProductCode = tool.ProductCode,
                Quantity = tool.Quantity,
                Status = tool.Status,
                Condition = tool.Condition,
                StorageLocation = tool.StorageLocation == null
                    ? null
                    : tool.StorageLocation.Name,
                PurchaseDate = tool.PurchaseDate,
                Seller = tool.Seller == null ? null : tool.Seller.Name,
                OriginalCostAmount = tool.OriginalCostAmount,
                OriginalCostCurrency = tool.OriginalCostCurrency,
                CostUsd = tool.CostUsd,
                CostEur = tool.CostEur,
                CostLocal = tool.CostLocal,
                LocalCurrencyCode = tool.LocalCurrencyCode,
                ExchangeRateUpdatedAt = tool.ExchangeRateUpdatedAt,
                ProductUrl = tool.ProductUrl,
                SerialNumber = tool.SerialNumber,
                WarrantyExpirationDate = tool.WarrantyExpirationDate,
                IsMaintenanceTrackingEnabled =
                    tool.IsMaintenanceTrackingEnabled,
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
                    .FirstOrDefault(),
                Notes = tool.Notes
            })
            .ToArrayAsync(cancellationToken);

        var maintenanceRecords = await dbContext.ToolMaintenanceRecords
            .AsNoTracking()
            .OrderBy(record => record.Tool!.Name)
            .ThenBy(record => record.ToolId)
            .ThenByDescending(record => record.MaintenanceDate)
            .ThenByDescending(record => record.Id)
            .Select(record => new ToolMaintenanceExportRow
            {
                Id = record.Id,
                ToolId = record.ToolId,
                ToolName = record.Tool!.Name,
                MaintenanceDate = record.MaintenanceDate,
                MaintenanceType = record.MaintenanceType,
                Description = record.Description,
                PartsReplaced = record.PartsReplaced,
                OriginalCostAmount = record.OriginalCostAmount,
                OriginalCostCurrency = record.OriginalCostCurrency,
                CostUsd = record.CostUsd,
                CostEur = record.CostEur,
                CostLocal = record.CostLocal,
                LocalCurrencyCode = record.LocalCurrencyCode,
                ExchangeRateUpdatedAt = record.ExchangeRateUpdatedAt,
                PerformedBy = record.PerformedBy,
                NextMaintenanceDate = record.NextMaintenanceDate,
                Notes = record.Notes
            })
            .ToArrayAsync(cancellationToken);

        var consumables = await dbContext.Consumables
            .AsNoTracking()
            .OrderBy(consumable => consumable.Name)
            .ThenBy(consumable => consumable.Id)
            .Select(consumable => new ConsumableExportRow
            {
                Id = consumable.Id,
                Name = consumable.Name,
                Category = consumable.ConsumableCategory!.Name,
                Manufacturer = consumable.Manufacturer == null
                    ? null
                    : consumable.Manufacturer.Name,
                ProductCode = consumable.ProductCode,
                TrackingMode = consumable.TrackingMode,
                CurrentQuantity = consumable.CurrentQuantity,
                QuantityUnit = consumable.QuantityUnit,
                ApproximateLevel = consumable.ApproximateLevel,
                MinimumQuantity = consumable.MinimumQuantity,
                TargetQuantity = consumable.TargetQuantity,
                PackageSize = consumable.PackageSize,
                StorageLocation = consumable.StorageLocation == null
                    ? null
                    : consumable.StorageLocation.Name,
                Seller = consumable.Seller == null
                    ? null
                    : consumable.Seller.Name,
                PurchaseDate = consumable.PurchaseDate,
                OriginalCostAmount = consumable.OriginalCostAmount,
                OriginalCostCurrency = consumable.OriginalCostCurrency,
                CostUsd = consumable.CostUsd,
                CostEur = consumable.CostEur,
                CostLocal = consumable.CostLocal,
                LocalCurrencyCode = consumable.LocalCurrencyCode,
                ExchangeRateUpdatedAt = consumable.ExchangeRateUpdatedAt,
                OpenedDate = consumable.OpenedDate,
                ExpirationDate = consumable.ExpirationDate,
                Notes = consumable.Notes,
                HasPhoto = dbContext.ConsumablePhotos.Any(
                    photo => photo.ConsumableId == consumable.Id),
                PhotoContentType = dbContext.ConsumablePhotos
                    .Where(photo => photo.ConsumableId == consumable.Id)
                    .Select(photo => photo.ContentType)
                    .SingleOrDefault(),
                PhotoWidth = dbContext.ConsumablePhotos
                    .Where(photo => photo.ConsumableId == consumable.Id)
                    .Select(photo => (int?)photo.Width)
                    .SingleOrDefault(),
                PhotoHeight = dbContext.ConsumablePhotos
                    .Where(photo => photo.ConsumableId == consumable.Id)
                    .Select(photo => (int?)photo.Height)
                    .SingleOrDefault(),
                PhotoSizeBytes = dbContext.ConsumablePhotos
                    .Where(photo => photo.ConsumableId == consumable.Id)
                    .Select(photo => (int?)photo.ContentLength)
                    .SingleOrDefault()
            })
            .ToArrayAsync(cancellationToken);

        var relationships = await dbContext.ToolConsumables
            .AsNoTracking()
            .OrderBy(relationship => relationship.Tool!.Name)
            .ThenBy(relationship => relationship.ToolId)
            .ThenBy(relationship => relationship.RelationshipType)
            .ThenBy(relationship => relationship.Consumable!.Name)
            .ThenBy(relationship => relationship.ConsumableId)
            .Select(relationship => new ToolConsumableExportRow
            {
                ToolId = relationship.ToolId,
                ToolName = relationship.Tool!.Name,
                ConsumableId = relationship.ConsumableId,
                ConsumableName = relationship.Consumable!.Name,
                RelationshipType = relationship.RelationshipType,
                Notes = relationship.Notes
            })
            .ToArrayAsync(cancellationToken);

        var toolCategories = await ProjectLookups(dbContext.ToolCategories)
            .ToArrayAsync(cancellationToken);
        var consumableCategories =
            await ProjectLookups(dbContext.ConsumableCategories)
                .ToArrayAsync(cancellationToken);
        var storageLocations = await ProjectLookups(dbContext.StorageLocations)
            .ToArrayAsync(cancellationToken);

        return new WorkshopExportData
        {
            Tools = tools,
            MaintenanceRecords = maintenanceRecords,
            Consumables = consumables,
            Relationships = relationships,
            ToolCategories = toolCategories,
            ConsumableCategories = consumableCategories,
            StorageLocations = storageLocations
        };
    }

    private static IQueryable<WorkshopLookupExportRow> ProjectLookups<TLookup>(
        IQueryable<TLookup> lookups)
        where TLookup : WorkshopLookupEntity
    {
        return lookups
            .AsNoTracking()
            .OrderBy(lookup => lookup.SortOrder)
            .ThenBy(lookup => lookup.Name)
            .ThenBy(lookup => lookup.Id)
            .Select(lookup => new WorkshopLookupExportRow
            {
                Id = lookup.Id,
                Name = lookup.Name,
                Description = lookup.Description,
                SortOrder = lookup.SortOrder,
                IsActive = lookup.IsActive
            });
    }
}
