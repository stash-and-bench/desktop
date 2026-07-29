using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.ModelKits;
using ModelKitManager.Application.Persistence;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Tests.Workshop;

public sealed class WorkshopPersistenceTests
{
    private static readonly DateTimeOffset FixedTimestamp =
        new(2026, 7, 29, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void DbContextFactory_ResolvesSingleInjectedConstructor()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedTimestamp));
        services.AddDbContextFactory<ModelKitManagerDbContext>(
            options => options.UseSqlite("Data Source=:memory:"));

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<
            IDbContextFactory<ModelKitManagerDbContext>>();
        using var dbContext = factory.CreateDbContext();

        Assert.NotNull(dbContext);
    }

    [Fact]
    public void DatabaseInitializer_SeedsConsumableCategoriesWithoutOverwritingValues()
    {
        using var connection = CreateOpenConnection();
        var factory = CreateFactory(connection);
        var initializer = new ModelKitManagerDatabaseInitializer(
            factory,
            new FixedTimeProvider(FixedTimestamp));

        initializer.Initialize();
        using (var dbContext = factory.CreateDbContext())
        {
            var blades = dbContext.ConsumableCategories.Single(
                category => category.Name == "Blades");
            blades.Description = "User description";
            blades.SortOrder = 99;
            blades.IsActive = false;
            dbContext.SaveChanges();
        }

        initializer.Initialize();
        using var verification = factory.CreateDbContext();
        var saved = verification.ConsumableCategories.Single(
            category => category.Name == "Blades");
        Assert.Equal("User description", saved.Description);
        Assert.Equal(99, saved.SortOrder);
        Assert.False(saved.IsActive);
        Assert.Contains(
            verification.ConsumableCategories,
            category => category.Name == "Replacement Parts");
    }

    [Fact]
    public async Task EfWorkshopStore_CreatesEditsAndDeletesTool()
    {
        await using var connection = CreateOpenConnection();
        await using (var dbContext = CreateContext(connection))
        {
            await dbContext.Database.EnsureCreatedAsync();
            dbContext.ToolCategories.Add(new ToolCategory { Name = "Cutting" });
            await dbContext.SaveChangesAsync();
        }

        var factory = CreateFactory(connection);
        var store = new EfWorkshopStore(factory);
        int categoryId;
        await using (var dbContext = CreateContext(connection))
        {
            categoryId = await dbContext.ToolCategories
                .Select(category => category.Id)
                .SingleAsync();
        }

        var created = await store.AddToolAsync(
            new Tool
            {
                Name = "Precision knife",
                ToolCategoryId = categoryId,
                Quantity = 2
            });

        Assert.True(created.Id > 0);
        created.Name = "Precision hobby knife";
        created.Quantity = 3;
        Assert.True(await store.UpdateToolAsync(created));

        var updated = await store.GetToolDetailsAsync(created.Id);
        Assert.NotNull(updated);
        Assert.Equal("Precision hobby knife", updated.Name);
        Assert.Equal(3, updated.Quantity);

        Assert.True(await store.DeleteToolAsync(created.Id));
        Assert.Null(await store.GetToolDetailsAsync(created.Id));
    }

    [Fact]
    public async Task EfWorkshopStore_CreatesEditsAndDeletesMaintenanceRecord()
    {
        await using var connection = CreateOpenConnection();
        int toolId;
        await using (var dbContext = CreateContext(connection))
        {
            await dbContext.Database.EnsureCreatedAsync();
            var category = new ToolCategory { Name = "Airbrushes" };
            dbContext.ToolCategories.Add(category);
            await dbContext.SaveChangesAsync();

            var tool = new Tool
            {
                Name = "Detail airbrush",
                ToolCategoryId = category.Id
            };
            dbContext.Tools.Add(tool);
            await dbContext.SaveChangesAsync();
            toolId = tool.Id;
        }

        var store = new EfWorkshopStore(CreateFactory(connection));
        var created = await store.AddMaintenanceRecordAsync(
            new ToolMaintenanceRecord
            {
                ToolId = toolId,
                MaintenanceDate = new DateOnly(2026, 7, 20),
                MaintenanceType = MaintenanceType.Cleaning,
                Description = "Flushed paint path",
                PartsReplaced = "Needle seal",
                OriginalCostAmount = 15,
                OriginalCostCurrency = CurrencyCode.Usd,
                CostUsd = 15,
                PerformedBy = "Owner",
                NextMaintenanceDate = new DateOnly(2026, 8, 20),
                Notes = "Used approved lubricant"
            });

        Assert.True(created.Id > 0);
        created.MaintenanceType = MaintenanceType.Repair;
        created.Description = "Replaced needle seal";
        created.CostUsd = 18;
        created.NextMaintenanceDate = new DateOnly(2026, 9, 20);
        Assert.True(await store.UpdateMaintenanceRecordAsync(created));

        var updated = await store.GetMaintenanceRecordDetailsAsync(created.Id);
        Assert.NotNull(updated);
        Assert.Equal("Detail airbrush", updated.ToolName);
        Assert.Equal(MaintenanceType.Repair, updated.MaintenanceType);
        Assert.Equal("Replaced needle seal", updated.Description);
        Assert.Equal(18, updated.CostUsd);
        Assert.Equal(new DateOnly(2026, 9, 20), updated.NextMaintenanceDate);

        Assert.True(await store.DeleteMaintenanceRecordAsync(created.Id));
        Assert.Empty(await store.ListMaintenanceHistoryAsync(toolId));
        Assert.Null(await store.GetMaintenanceRecordDetailsAsync(created.Id));
    }

    [Fact]
    public async Task EfWorkshopStore_CreatesEditsAndDeletesConsumable()
    {
        await using var connection = CreateOpenConnection();
        int categoryId;
        await using (var dbContext = CreateContext(connection))
        {
            await dbContext.Database.EnsureCreatedAsync();
            var category = new ConsumableCategory { Name = "Blades" };
            dbContext.ConsumableCategories.Add(category);
            await dbContext.SaveChangesAsync();
            categoryId = category.Id;
        }

        var store = new EfWorkshopStore(CreateFactory(connection));
        var created = await store.AddConsumableAsync(
            new Consumable
            {
                Name = "Hobby blades",
                ConsumableCategoryId = categoryId,
                TrackingMode = ConsumableTrackingMode.ExactQuantity,
                CurrentQuantity = 10,
                QuantityUnit = ConsumableQuantityUnit.Pieces,
                MinimumQuantity = 3,
                TargetQuantity = 20
            });

        Assert.True(created.Id > 0);
        created.Name = "Precision hobby blades";
        created.CurrentQuantity = 8;
        created.TargetQuantity = 16;
        Assert.True(await store.UpdateConsumableAsync(created));

        var updated = await store.GetConsumableDetailsAsync(created.Id);
        Assert.NotNull(updated);
        Assert.Equal("Precision hobby blades", updated.Name);
        Assert.Equal(8, updated.CurrentQuantity);
        Assert.Equal(16, updated.TargetQuantity);

        Assert.True(await store.DeleteConsumableAsync(created.Id));
        Assert.Null(await store.GetConsumableDetailsAsync(created.Id));
    }

    [Fact]
    public async Task ConsumableList_AppliesSearchStockExpirationAndLookupFilters()
    {
        await using var connection = CreateOpenConnection();
        var seeded = await SeedConsumableQueriesAsync(connection);
        var service = CreateWorkshopService(
            new EfWorkshopStore(CreateFactory(connection)),
            new FixedTimeProvider(FixedTimestamp));

        foreach (var searchText in new[]
        {
            "precision",
            "tamiya",
            "bl-1",
            "replacement",
            "sharp"
        })
        {
            var result = await service.ListConsumableItemsAsync(
                new ConsumableListQuery { SearchText = searchText });
            Assert.Equal(seeded.ExactLowId, Assert.Single(result).Id);
        }

        var lowStock = await service.ListConsumableItemsAsync(
            new ConsumableListQuery
            {
                StockState = ConsumableStockState.LowStock
            });
        Assert.Equal(
            [seeded.ApproximateLowId, seeded.ExactLowId],
            lowStock.Select(item => item.Id));
        Assert.All(
            lowStock,
            item => Assert.Equal(
                ConsumableStockState.LowStock,
                item.StockState));
        var exactLow = lowStock.Single(item => item.Id == seeded.ExactLowId);
        Assert.Equal(5, exactLow.TargetQuantity);
        Assert.Equal("Hobby shop", exactLow.Seller);
        Assert.Equal("https://example.test/blades", exactLow.ProductUrl);

        var needsRestock = await service.ListConsumableItemsAsync(
            new ConsumableListQuery { NeedsRestockOnly = true });
        Assert.Equal(
            [
                seeded.ApproximateLowId,
                seeded.OutOfStockId,
                seeded.ExactLowId
            ],
            needsRestock.Select(item => item.Id));

        var combined = await service.ListConsumableItemsAsync(
            new ConsumableListQuery
            {
                CategoryId = seeded.PrimaryCategoryId,
                ManufacturerId = seeded.ManufacturerId,
                TrackingMode = ConsumableTrackingMode.ExactQuantity,
                StorageLocationId = seeded.StorageLocationId
            });
        Assert.Equal(seeded.ExactLowId, Assert.Single(combined).Id);

        var expiringSoon = await service.ListConsumableItemsAsync(
            new ConsumableListQuery
            {
                ExpirationState = ConsumableExpirationState.ExpiringSoon,
                SortBy = ConsumableSortField.ExpirationDate
            });
        Assert.Equal(
            [seeded.ExactAtMinimumId, seeded.ApproximateLowId],
            expiringSoon.Select(item => item.Id));
        Assert.All(
            expiringSoon,
            item => Assert.Equal(
                ConsumableExpirationState.ExpiringSoon,
                item.ExpirationState));

        var noExpiration = await service.ListConsumableItemsAsync(
            new ConsumableListQuery
            {
                ExpirationState =
                    ConsumableExpirationState.NoExpirationDate
            });
        Assert.Equal(seeded.NotTrackedId, Assert.Single(noExpiration).Id);

        var outOfStock = await service.ListConsumableItemsAsync(
            new ConsumableListQuery
            {
                StockState = ConsumableStockState.OutOfStock
            });
        Assert.Equal(seeded.OutOfStockId, Assert.Single(outOfStock).Id);
    }

    [Theory]
    [InlineData(ConsumableSortField.Name)]
    [InlineData(ConsumableSortField.Category)]
    [InlineData(ConsumableSortField.Manufacturer)]
    [InlineData(ConsumableSortField.StockStatus)]
    [InlineData(ConsumableSortField.ExpirationDate)]
    [InlineData(ConsumableSortField.PurchaseDate)]
    public async Task ConsumableList_SortsByEverySupportedField(
        ConsumableSortField sortField)
    {
        await using var connection = CreateOpenConnection();
        await SeedConsumableQueriesAsync(connection);
        var store = new EfWorkshopStore(CreateFactory(connection));

        var ascending = await store.ListConsumableItemsAsync(
            new ConsumableListQuery
            {
                SortBy = sortField,
                SortDirection = SortDirection.Ascending
            },
            new DateOnly(2026, 7, 29),
            new DateOnly(2026, 8, 28));
        var descending = await store.ListConsumableItemsAsync(
            new ConsumableListQuery
            {
                SortBy = sortField,
                SortDirection = SortDirection.Descending
            },
            new DateOnly(2026, 7, 29),
            new DateOnly(2026, 8, 28));

        Assert.Equal(5, ascending.Count);
        Assert.Equal(5, descending.Count);
        Assert.Equal(
            ascending.Select(item => item.Id).Order(),
            descending.Select(item => item.Id).Order());
    }

    [Fact]
    public async Task MaintenanceHistory_UsesNewestDateThenGreatestIdForActiveSchedule()
    {
        await using var connection = CreateOpenConnection();
        int toolId;
        int sameDateFirstId;
        int sameDateLastId;
        await using (var dbContext = CreateContext(connection))
        {
            await dbContext.Database.EnsureCreatedAsync();
            var category = new ToolCategory { Name = "Cutting" };
            dbContext.ToolCategories.Add(category);
            await dbContext.SaveChangesAsync();

            var tool = new Tool
            {
                Name = "Precision knife",
                ToolCategoryId = category.Id,
                IsMaintenanceTrackingEnabled = true
            };
            dbContext.Tools.Add(tool);
            await dbContext.SaveChangesAsync();
            toolId = tool.Id;

            var older = new ToolMaintenanceRecord
            {
                ToolId = tool.Id,
                MaintenanceDate = new DateOnly(2026, 6, 1),
                MaintenanceType = MaintenanceType.Cleaning,
                Description = "Older record",
                NextMaintenanceDate = new DateOnly(2026, 7, 1)
            };
            var sameDateFirst = new ToolMaintenanceRecord
            {
                ToolId = tool.Id,
                MaintenanceDate = new DateOnly(2026, 7, 15),
                MaintenanceType = MaintenanceType.Inspection,
                Description = "First record on latest date",
                NextMaintenanceDate = new DateOnly(2026, 8, 1)
            };
            var sameDateLast = new ToolMaintenanceRecord
            {
                ToolId = tool.Id,
                MaintenanceDate = new DateOnly(2026, 7, 15),
                MaintenanceType = MaintenanceType.Repair,
                Description = "Last record on latest date",
                NextMaintenanceDate = new DateOnly(2026, 9, 1)
            };
            dbContext.ToolMaintenanceRecords.AddRange(
                older,
                sameDateFirst,
                sameDateLast);
            await dbContext.SaveChangesAsync();
            sameDateFirstId = sameDateFirst.Id;
            sameDateLastId = sameDateLast.Id;
        }

        var store = new EfWorkshopStore(CreateFactory(connection));
        var history = await store.ListMaintenanceHistoryAsync(toolId);
        var details = await store.GetToolDetailsAsync(toolId);

        Assert.Equal(
            [sameDateLastId, sameDateFirstId],
            history.Take(2).Select(record => record.Id));
        Assert.NotNull(details);
        Assert.Equal(new DateOnly(2026, 7, 15), details.LastMaintenanceDate);
        Assert.Equal(MaintenanceType.Repair, details.LastMaintenanceType);
        Assert.Equal(new DateOnly(2026, 9, 1), details.NextMaintenanceDate);
    }

    [Fact]
    public async Task MaintenanceDue_UsesActiveScheduleTrackingFiltersAndThirtyDayWindow()
    {
        await using var connection = CreateOpenConnection();
        var seeded = await SeedMaintenanceDueAsync(connection);
        var service = CreateWorkshopService(
            new EfWorkshopStore(CreateFactory(connection)),
            new FixedTimeProvider(FixedTimestamp));

        var all = await service.ListMaintenanceDueAsync();

        Assert.Equal(
            [
                seeded.OverdueToolId,
                seeded.DueTodayToolId,
                seeded.WindowBoundaryToolId
            ],
            all.Select(item => item.ToolId));
        Assert.Collection(
            all,
            item =>
            {
                Assert.Equal(ToolMaintenanceState.Overdue, item.MaintenanceState);
                Assert.Equal(-1, item.DaysUntilDue);
            },
            item =>
            {
                Assert.Equal(ToolMaintenanceState.DueToday, item.MaintenanceState);
                Assert.Equal(0, item.DaysUntilDue);
            },
            item =>
            {
                Assert.Equal(ToolMaintenanceState.Upcoming, item.MaintenanceState);
                Assert.Equal(30, item.DaysUntilDue);
            });

        await AssertSingleDueFilterAsync(
            service,
            new MaintenanceDueQuery
            {
                MaintenanceState = ToolMaintenanceState.Overdue
            },
            seeded.OverdueToolId);
        await AssertSingleDueFilterAsync(
            service,
            new MaintenanceDueQuery
            {
                MaintenanceState = ToolMaintenanceState.DueToday
            },
            seeded.DueTodayToolId);
        await AssertSingleDueFilterAsync(
            service,
            new MaintenanceDueQuery
            {
                MaintenanceState = ToolMaintenanceState.Upcoming
            },
            seeded.WindowBoundaryToolId);
        await AssertSingleDueFilterAsync(
            service,
            new MaintenanceDueQuery
            {
                CategoryId = seeded.SecondaryCategoryId
            },
            seeded.WindowBoundaryToolId);
        await AssertSingleDueFilterAsync(
            service,
            new MaintenanceDueQuery
            {
                MaintenanceType = MaintenanceType.Repair
            },
            seeded.DueTodayToolId);

        Assert.Empty(
            await service.ListMaintenanceDueAsync(
                new MaintenanceDueQuery
                {
                    MaintenanceState = ToolMaintenanceState.NotTracked
                }));
        Assert.Empty(
            await service.ListMaintenanceDueAsync(
                new MaintenanceDueQuery
                {
                    MaintenanceState = ToolMaintenanceState.NoSchedule
                }));
    }

    [Fact]
    public async Task ToolList_SearchesAllSupportedTextFieldsCaseInsensitively()
    {
        await using var connection = CreateOpenConnection();
        var seeded = await SeedQueryToolsAsync(connection);
        var store = new EfWorkshopStore(CreateFactory(connection));

        foreach (var searchText in new[]
        {
            "precision",
            "iwata",
            "hp-cs",
            "dual action",
            "needle"
        })
        {
            var result = await store.ListToolItemsAsync(
                new ToolListQuery { SearchText = searchText });

            Assert.Single(result);
            Assert.Equal(seeded.PrimaryToolId, result[0].Id);
        }
    }

    [Fact]
    public async Task ToolList_AppliesCombinedFilters()
    {
        await using var connection = CreateOpenConnection();
        var seeded = await SeedQueryToolsAsync(connection);
        var store = new EfWorkshopStore(CreateFactory(connection));

        var result = await store.ListToolItemsAsync(
            new ToolListQuery
            {
                CategoryId = seeded.PrimaryCategoryId,
                ManufacturerId = seeded.PrimaryManufacturerId,
                Status = ToolStatus.InUse,
                Condition = ToolCondition.Excellent,
                StorageLocationId = seeded.PrimaryStorageLocationId,
                FavoritesOnly = true
            });

        var tool = Assert.Single(result);
        Assert.Equal(seeded.PrimaryToolId, tool.Id);
        Assert.Equal(new DateOnly(2026, 8, 1), tool.NextMaintenanceDate);
    }

    [Theory]
    [InlineData(ToolSortField.Name)]
    [InlineData(ToolSortField.Category)]
    [InlineData(ToolSortField.Manufacturer)]
    [InlineData(ToolSortField.PurchaseDate)]
    [InlineData(ToolSortField.Status)]
    [InlineData(ToolSortField.Condition)]
    [InlineData(ToolSortField.NextMaintenanceDate)]
    public async Task ToolList_SortsBySupportedField(ToolSortField sortField)
    {
        await using var connection = CreateOpenConnection();
        await SeedQueryToolsAsync(connection);
        var store = new EfWorkshopStore(CreateFactory(connection));

        var ascending = await store.ListToolItemsAsync(
            new ToolListQuery
            {
                SortBy = sortField,
                SortDirection = SortDirection.Ascending
            });
        var descending = await store.ListToolItemsAsync(
            new ToolListQuery
            {
                SortBy = sortField,
                SortDirection = SortDirection.Descending
            });

        Assert.Equal(2, ascending.Count);
        Assert.Equal(ascending.Select(tool => tool.Id).Reverse(), descending.Select(tool => tool.Id));
    }

    [Fact]
    public void Model_HasRequiredIndexesKeysAndDeleteBehaviors()
    {
        using var connection = CreateOpenConnection();
        using var dbContext = CreateContext(connection);

        var tool = dbContext.Model.FindEntityType(typeof(Tool));
        var maintenance = dbContext.Model.FindEntityType(typeof(ToolMaintenanceRecord));
        var consumable = dbContext.Model.FindEntityType(typeof(Consumable));
        var relationship = dbContext.Model.FindEntityType(typeof(ToolConsumable));
        var toolCategory = dbContext.Model.FindEntityType(typeof(ToolCategory));

        Assert.NotNull(tool);
        Assert.NotNull(maintenance);
        Assert.NotNull(consumable);
        Assert.NotNull(relationship);
        Assert.NotNull(toolCategory);

        AssertIndex(tool!, nameof(Tool.Name));
        AssertIndex(tool!, nameof(Tool.ToolCategoryId));
        AssertIndex(tool!, nameof(Tool.ManufacturerId));
        AssertIndex(tool!, nameof(Tool.Status));
        AssertIndex(tool!, nameof(Tool.Condition));
        AssertIndex(
            maintenance!,
            nameof(ToolMaintenanceRecord.ToolId),
            nameof(ToolMaintenanceRecord.MaintenanceDate));
        AssertIndex(maintenance!, nameof(ToolMaintenanceRecord.NextMaintenanceDate));
        AssertIndex(consumable!, nameof(Consumable.Name));
        AssertIndex(consumable!, nameof(Consumable.ConsumableCategoryId));
        AssertIndex(consumable!, nameof(Consumable.ManufacturerId));
        AssertIndex(consumable!, nameof(Consumable.ExpirationDate));
        AssertIndex(relationship!, nameof(ToolConsumable.ConsumableId));

        Assert.Equal(
            [
                nameof(ToolConsumable.ToolId),
                nameof(ToolConsumable.ConsumableId),
                nameof(ToolConsumable.RelationshipType)
            ],
            relationship!.FindPrimaryKey()!.Properties.Select(property => property.Name));
        Assert.Contains(
            relationship.GetIndexes(),
            index => index.IsUnique
                && index.Properties.Select(property => property.Name).SequenceEqual(
                [
                    nameof(ToolConsumable.ToolId),
                    nameof(ToolConsumable.ConsumableId),
                    nameof(ToolConsumable.RelationshipType)
                ]));

        Assert.True(
            toolCategory!.GetIndexes().Single(
                index => index.Properties.Single().Name == nameof(ToolCategory.Name)).IsUnique);

        AssertDeleteBehavior<Tool, ToolCategory>(tool!, DeleteBehavior.Restrict);
        AssertDeleteBehavior<Consumable, ConsumableCategory>(
            consumable!,
            DeleteBehavior.Restrict);
        AssertDeleteBehavior<Tool, Manufacturer>(tool!, DeleteBehavior.SetNull);
        AssertDeleteBehavior<Tool, Seller>(tool!, DeleteBehavior.SetNull);
        AssertDeleteBehavior<Tool, StorageLocation>(tool!, DeleteBehavior.SetNull);
        AssertDeleteBehavior<ToolMaintenanceRecord, Tool>(
            maintenance!,
            DeleteBehavior.Cascade);
        AssertDeleteBehavior<ToolConsumable, Tool>(
            relationship,
            DeleteBehavior.Cascade);
        AssertDeleteBehavior<ToolConsumable, Consumable>(
            relationship,
            DeleteBehavior.Cascade);
    }

    [Fact]
    public async Task DeletingTool_CascadesMaintenanceAndRelationshipsButKeepsSharedData()
    {
        await using var connection = CreateOpenConnection();
        await using var dbContext = CreateContext(connection);
        await dbContext.Database.EnsureCreatedAsync();

        var manufacturer = new Manufacturer { Name = "Tamiya" };
        var toolCategory = new ToolCategory { Name = "Airbrushes" };
        var consumableCategory = new ConsumableCategory { Name = "Paint" };
        dbContext.AddRange(manufacturer, toolCategory, consumableCategory);
        await dbContext.SaveChangesAsync();

        var tool = new Tool
        {
            Name = "Airbrush",
            ToolCategoryId = toolCategory.Id,
            ManufacturerId = manufacturer.Id
        };
        var consumable = new Consumable
        {
            Name = "Primer",
            ConsumableCategoryId = consumableCategory.Id
        };
        dbContext.AddRange(tool, consumable);
        await dbContext.SaveChangesAsync();

        dbContext.Add(
            new ToolMaintenanceRecord
            {
                ToolId = tool.Id,
                MaintenanceDate = new DateOnly(2026, 7, 1),
                MaintenanceType = MaintenanceType.Cleaning,
                Description = "Cleaned nozzle"
            });
        dbContext.Add(
            new ToolConsumable
            {
                ToolId = tool.Id,
                ConsumableId = consumable.Id,
                RelationshipType = ToolConsumableRelationshipType.Compatible
            });
        await dbContext.SaveChangesAsync();

        Assert.Equal(FixedTimestamp, tool.CreatedAt);
        Assert.Equal(FixedTimestamp, tool.UpdatedAt);

        dbContext.Remove(tool);
        await dbContext.SaveChangesAsync();

        Assert.Empty(await dbContext.ToolMaintenanceRecords.ToListAsync());
        Assert.Empty(await dbContext.ToolConsumables.ToListAsync());
        Assert.Single(await dbContext.Consumables.ToListAsync());
        Assert.Single(await dbContext.Manufacturers.ToListAsync());
        Assert.Single(await dbContext.ToolCategories.ToListAsync());
    }

    [Fact]
    public async Task ReferencedCategory_CannotBeDeleted()
    {
        await using var connection = CreateOpenConnection();
        int categoryId;

        await using (var firstContext = CreateContext(connection))
        {
            await firstContext.Database.EnsureCreatedAsync();

            var category = new ToolCategory { Name = "Cutting" };
            firstContext.Add(category);
            await firstContext.SaveChangesAsync();
            firstContext.Add(new Tool { Name = "Knife", ToolCategoryId = category.Id });
            await firstContext.SaveChangesAsync();
            categoryId = category.Id;
        }

        await using var secondContext = CreateContext(connection);
        var savedCategory = await secondContext.ToolCategories.SingleAsync(
            category => category.Id == categoryId);
        secondContext.Remove(savedCategory);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => secondContext.SaveChangesAsync());
    }

    [Fact]
    public async Task CategoryName_IsUniqueUsingNoCaseComparison()
    {
        await using var connection = CreateOpenConnection();
        await using (var firstContext = CreateContext(connection))
        {
            await firstContext.Database.EnsureCreatedAsync();
            firstContext.Add(new ToolCategory { Name = "Painting" });
            await firstContext.SaveChangesAsync();
        }

        await using var secondContext = CreateContext(connection);
        secondContext.Add(new ToolCategory { Name = "painting" });

        await Assert.ThrowsAsync<DbUpdateException>(
            () => secondContext.SaveChangesAsync());
    }

    [Fact]
    public async Task ToolConsumableCombination_IsUnique()
    {
        await using var connection = CreateOpenConnection();
        int toolId;
        int consumableId;

        await using (var firstContext = CreateContext(connection))
        {
            await firstContext.Database.EnsureCreatedAsync();
            var toolCategory = new ToolCategory { Name = "Airbrushes" };
            var consumableCategory = new ConsumableCategory { Name = "Paint" };
            firstContext.AddRange(toolCategory, consumableCategory);
            await firstContext.SaveChangesAsync();

            var tool = new Tool { Name = "Airbrush", ToolCategoryId = toolCategory.Id };
            var consumable = new Consumable
            {
                Name = "Thinner",
                ConsumableCategoryId = consumableCategory.Id
            };
            firstContext.AddRange(tool, consumable);
            await firstContext.SaveChangesAsync();

            toolId = tool.Id;
            consumableId = consumable.Id;
            firstContext.Add(
                new ToolConsumable
                {
                    ToolId = toolId,
                    ConsumableId = consumableId,
                    RelationshipType = ToolConsumableRelationshipType.Required
                });
            firstContext.Add(
                new ToolConsumable
                {
                    ToolId = toolId,
                    ConsumableId = consumableId,
                    RelationshipType =
                        ToolConsumableRelationshipType.Recommended
                });
            await firstContext.SaveChangesAsync();
        }

        await using var secondContext = CreateContext(connection);
        secondContext.Add(
            new ToolConsumable
            {
                ToolId = toolId,
                ConsumableId = consumableId,
                RelationshipType = ToolConsumableRelationshipType.Required
            });

        await Assert.ThrowsAsync<DbUpdateException>(
            () => secondContext.SaveChangesAsync());
    }

    [Fact]
    public async Task RelationshipQueries_ProjectBothDirectionsAndRequiredStock()
    {
        await using var connection = CreateOpenConnection();
        int airbrushId;
        int compressorId;
        int bladeId;
        int cleanerId;

        await using (var dbContext = CreateContext(connection))
        {
            await dbContext.Database.EnsureCreatedAsync();

            var toolCategory = new ToolCategory { Name = "Air tools" };
            var consumableCategory = new ConsumableCategory
            {
                Name = "Replacement Parts"
            };
            var toolMaker = new Manufacturer { Name = "Iwata" };
            var consumableMaker = new Manufacturer { Name = "Olfa" };
            var drawer = new StorageLocation { Name = "Parts drawer" };
            dbContext.AddRange(
                toolCategory,
                consumableCategory,
                toolMaker,
                consumableMaker,
                drawer);
            await dbContext.SaveChangesAsync();

            var airbrush = new Tool
            {
                Name = "Airbrush",
                ToolCategoryId = toolCategory.Id,
                ManufacturerId = toolMaker.Id,
                ProductCode = "AB-1",
                Status = ToolStatus.InUse
            };
            var compressor = new Tool
            {
                Name = "Compressor",
                ToolCategoryId = toolCategory.Id,
                ManufacturerId = toolMaker.Id,
                ProductCode = "CP-1",
                Status = ToolStatus.Available
            };
            var blade = new Consumable
            {
                Name = "No. 11 blade",
                ConsumableCategoryId = consumableCategory.Id,
                ManufacturerId = consumableMaker.Id,
                ProductCode = "BL-11",
                TrackingMode = ConsumableTrackingMode.ExactQuantity,
                CurrentQuantity = 1,
                QuantityUnit = ConsumableQuantityUnit.Pieces,
                MinimumQuantity = 2,
                StorageLocationId = drawer.Id
            };
            var needle = new Consumable
            {
                Name = "0.35 mm needle",
                ConsumableCategoryId = consumableCategory.Id,
                TrackingMode = ConsumableTrackingMode.ExactQuantity,
                CurrentQuantity = 2,
                QuantityUnit = ConsumableQuantityUnit.Pieces
            };
            var filter = new Consumable
            {
                Name = "Spray booth filter",
                ConsumableCategoryId = consumableCategory.Id,
                TrackingMode = ConsumableTrackingMode.ApproximateLevel,
                ApproximateLevel = ConsumableApproximateLevel.Empty
            };
            var cleaner = new Consumable
            {
                Name = "Airbrush cleaner",
                ConsumableCategoryId = consumableCategory.Id,
                TrackingMode = ConsumableTrackingMode.ApproximateLevel,
                ApproximateLevel = ConsumableApproximateLevel.Half
            };
            dbContext.AddRange(
                airbrush,
                compressor,
                blade,
                needle,
                filter,
                cleaner);
            await dbContext.SaveChangesAsync();

            airbrushId = airbrush.Id;
            compressorId = compressor.Id;
            bladeId = blade.Id;
            cleanerId = cleaner.Id;

            dbContext.ToolConsumables.AddRange(
                new ToolConsumable
                {
                    ToolId = airbrush.Id,
                    ConsumableId = blade.Id,
                    RelationshipType = ToolConsumableRelationshipType.Required,
                    Notes = "Keep a spare"
                },
                new ToolConsumable
                {
                    ToolId = airbrush.Id,
                    ConsumableId = needle.Id,
                    RelationshipType = ToolConsumableRelationshipType.Required
                },
                new ToolConsumable
                {
                    ToolId = airbrush.Id,
                    ConsumableId = filter.Id,
                    RelationshipType = ToolConsumableRelationshipType.Required
                },
                new ToolConsumable
                {
                    ToolId = airbrush.Id,
                    ConsumableId = cleaner.Id,
                    RelationshipType =
                        ToolConsumableRelationshipType.ReplacementPart
                },
                new ToolConsumable
                {
                    ToolId = airbrush.Id,
                    ConsumableId = blade.Id,
                    RelationshipType =
                        ToolConsumableRelationshipType.Recommended
                },
                new ToolConsumable
                {
                    ToolId = compressor.Id,
                    ConsumableId = blade.Id,
                    RelationshipType =
                        ToolConsumableRelationshipType.Compatible
                });
            await dbContext.SaveChangesAsync();
        }

        var store = new EfWorkshopStore(CreateFactory(connection));
        var service = CreateWorkshopService(store, TimeProvider.System);

        var toolRelationships =
            await service.ListToolConsumableRelationshipsForToolAsync(
                airbrushId);
        var required = toolRelationships
            .Where(relationship =>
                relationship.RelationshipType
                    == ToolConsumableRelationshipType.Required)
            .ToArray();

        Assert.Equal(5, toolRelationships.Count);
        Assert.Equal(3, required.Length);
        Assert.Equal(
            [
                ConsumableStockState.InStock,
                ConsumableStockState.LowStock,
                ConsumableStockState.OutOfStock
            ],
            required.Select(relationship => relationship.StockState));
        Assert.Equal(
            [
                ToolConsumableRelationshipType.Required,
                ToolConsumableRelationshipType.Required,
                ToolConsumableRelationshipType.Required,
                ToolConsumableRelationshipType.ReplacementPart,
                ToolConsumableRelationshipType.Recommended
            ],
            toolRelationships.Select(
                relationship => relationship.RelationshipType));

        var reverse =
            await service.ListToolConsumableRelationshipsForConsumableAsync(
                bladeId);
        Assert.Equal(3, reverse.Count);
        Assert.Contains(
            reverse,
            relationship =>
                relationship.ToolId == compressorId
                && relationship.RelationshipType
                    == ToolConsumableRelationshipType.Compatible);
        Assert.All(reverse, relationship => Assert.Equal("Olfa", relationship.ConsumableManufacturer));

        Assert.Equal(
            4,
            await service.CountRelatedConsumablesForToolAsync(airbrushId));
        Assert.Equal(
            2,
            await service.CountRelatedToolsForConsumableAsync(bladeId));

        Assert.Empty(
            await service.SearchConsumableRelationshipCandidatesAsync(
                airbrushId,
                ToolConsumableRelationshipType.Required,
                "BL-11"));
        var cleanerCandidate = Assert.Single(
            await service.SearchConsumableRelationshipCandidatesAsync(
                airbrushId,
                ToolConsumableRelationshipType.Required,
                "cleaner"));
        Assert.Equal(cleanerId, cleanerCandidate.Id);
        Assert.Equal(
            ConsumableStockState.InStock,
            cleanerCandidate.StockState);

        var toolCandidate = Assert.Single(
            await service.SearchToolRelationshipCandidatesAsync(
                bladeId,
                ToolConsumableRelationshipType.Required,
                "CP-1"));
        Assert.Equal(compressorId, toolCandidate.Id);
    }

    [Fact]
    public async Task RelationshipUpdateAndRemoval_PreserveToolAndConsumable()
    {
        await using var connection = CreateOpenConnection();
        int toolId;
        int consumableId;

        await using (var dbContext = CreateContext(connection))
        {
            await dbContext.Database.EnsureCreatedAsync();
            var toolCategory = new ToolCategory { Name = "Cutting" };
            var consumableCategory = new ConsumableCategory { Name = "Blades" };
            dbContext.AddRange(toolCategory, consumableCategory);
            await dbContext.SaveChangesAsync();

            var tool = new Tool
            {
                Name = "Knife",
                ToolCategoryId = toolCategory.Id
            };
            var consumable = new Consumable
            {
                Name = "Blade",
                ConsumableCategoryId = consumableCategory.Id
            };
            dbContext.AddRange(tool, consumable);
            await dbContext.SaveChangesAsync();
            toolId = tool.Id;
            consumableId = consumable.Id;

            dbContext.ToolConsumables.Add(
                new ToolConsumable
                {
                    ToolId = toolId,
                    ConsumableId = consumableId,
                    RelationshipType =
                        ToolConsumableRelationshipType.Compatible,
                    Notes = "Old"
                });
            await dbContext.SaveChangesAsync();
        }

        var store = new EfWorkshopStore(CreateFactory(connection));
        var service = CreateWorkshopService(store, TimeProvider.System);
        var updated = await service.UpdateToolConsumableAsync(
            toolId,
            consumableId,
            ToolConsumableRelationshipType.Compatible,
            new ToolConsumable
            {
                ToolId = toolId,
                ConsumableId = consumableId,
                RelationshipType = ToolConsumableRelationshipType.Required,
                Notes = "New note"
            });

        Assert.True(updated.IsSuccess);
        var relationship = Assert.Single(
            await service.ListToolConsumableRelationshipsForToolAsync(toolId));
        Assert.Equal(
            ToolConsumableRelationshipType.Required,
            relationship.RelationshipType);
        Assert.Equal("New note", relationship.Notes);

        Assert.True(
            await service.DeleteToolConsumableAsync(
                toolId,
                consumableId,
                ToolConsumableRelationshipType.Required));

        await using var verification = CreateContext(connection);
        Assert.Empty(await verification.ToolConsumables.ToListAsync());
        Assert.NotNull(
            await verification.Tools.SingleOrDefaultAsync(
                tool => tool.Id == toolId));
        Assert.NotNull(
            await verification.Consumables.SingleOrDefaultAsync(
                consumable => consumable.Id == consumableId));
    }

    [Fact]
    public async Task DeletingConsumable_CascadesRelationshipAndPreservesTool()
    {
        await using var connection = CreateOpenConnection();
        int toolId;
        int consumableId;

        await using (var dbContext = CreateContext(connection))
        {
            await dbContext.Database.EnsureCreatedAsync();
            var toolCategory = new ToolCategory { Name = "Airbrushes" };
            var consumableCategory = new ConsumableCategory { Name = "Filters" };
            dbContext.AddRange(toolCategory, consumableCategory);
            await dbContext.SaveChangesAsync();

            var tool = new Tool
            {
                Name = "Spray booth",
                ToolCategoryId = toolCategory.Id
            };
            var consumable = new Consumable
            {
                Name = "Filter",
                ConsumableCategoryId = consumableCategory.Id
            };
            dbContext.AddRange(tool, consumable);
            await dbContext.SaveChangesAsync();
            toolId = tool.Id;
            consumableId = consumable.Id;

            dbContext.ToolConsumables.Add(
                new ToolConsumable
                {
                    ToolId = toolId,
                    ConsumableId = consumableId,
                    RelationshipType = ToolConsumableRelationshipType.Required
                });
            await dbContext.SaveChangesAsync();
        }

        var store = new EfWorkshopStore(CreateFactory(connection));
        Assert.True(await store.DeleteConsumableAsync(consumableId));

        await using var verification = CreateContext(connection);
        Assert.Empty(await verification.ToolConsumables.ToListAsync());
        Assert.NotNull(
            await verification.Tools.SingleOrDefaultAsync(
                tool => tool.Id == toolId));
        Assert.Null(
            await verification.Consumables.SingleOrDefaultAsync(
                consumable => consumable.Id == consumableId));
    }

    [Fact]
    public async Task WorkshopMigration_AppliesAfterExistingModelKitSchema()
    {
        await using var connection = CreateOpenConnection();
        await using var dbContext = CreateContext(connection);
        var migrator = dbContext.Database.GetService<IMigrator>();

        await migrator.MigrateAsync("20260603070215_AlignLocalCurrencyColumns");
        Assert.False(await TableExistsAsync(connection, "Tools"));

        await migrator.MigrateAsync();

        foreach (var tableName in new[]
        {
            "ToolCategories",
            "Tools",
            "ToolMaintenanceRecords",
            "ConsumableCategories",
            "Consumables",
            "ToolConsumables",
            "StorageLocations"
        })
        {
            Assert.True(await TableExistsAsync(connection, tableName), tableName);
        }
    }

    private static SqliteConnection CreateOpenConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        return connection;
    }

    private static ModelKitManagerDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<ModelKitManagerDbContext>()
            .UseSqlite(connection)
            .Options;

        return new ModelKitManagerDbContext(
            options,
            new FixedTimeProvider(FixedTimestamp));
    }

    private static IDbContextFactory<ModelKitManagerDbContext> CreateFactory(
        SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<ModelKitManagerDbContext>()
            .UseSqlite(connection)
            .Options;

        return new TestDbContextFactory(options);
    }

    private static async Task<QuerySeedResult> SeedQueryToolsAsync(
        SqliteConnection connection)
    {
        await using var dbContext = CreateContext(connection);
        await dbContext.Database.EnsureCreatedAsync();

        var airbrushes = new ToolCategory { Name = "Airbrushes", SortOrder = 1 };
        var cutting = new ToolCategory { Name = "Cutting", SortOrder = 2 };
        var iwata = new Manufacturer { Name = "Iwata" };
        var tamiya = new Manufacturer { Name = "Tamiya" };
        var bench = new StorageLocation { Name = "Workbench" };
        var drawer = new StorageLocation { Name = "Drawer" };
        dbContext.AddRange(airbrushes, cutting, iwata, tamiya, bench, drawer);
        await dbContext.SaveChangesAsync();

        var primary = new Tool
        {
            Name = "Precision airbrush",
            ToolCategoryId = airbrushes.Id,
            ManufacturerId = iwata.Id,
            ProductCode = "HP-CS",
            Description = "Dual action airbrush",
            Notes = "Includes spare needle",
            Quantity = 2,
            Status = ToolStatus.InUse,
            Condition = ToolCondition.Excellent,
            StorageLocationId = bench.Id,
            PurchaseDate = new DateOnly(2025, 1, 1),
            IsFavorite = true,
            IsMaintenanceTrackingEnabled = true
        };
        var secondary = new Tool
        {
            Name = "Side cutter",
            ToolCategoryId = cutting.Id,
            ManufacturerId = tamiya.Id,
            ProductCode = "CUT-1",
            Description = "Plastic cutter",
            Quantity = 1,
            Status = ToolStatus.Available,
            Condition = ToolCondition.Good,
            StorageLocationId = drawer.Id,
            PurchaseDate = new DateOnly(2026, 1, 1)
        };
        dbContext.AddRange(primary, secondary);
        await dbContext.SaveChangesAsync();
        dbContext.ToolMaintenanceRecords.AddRange(
            new ToolMaintenanceRecord
            {
                ToolId = primary.Id,
                MaintenanceDate = new DateOnly(2026, 1, 1),
                MaintenanceType = MaintenanceType.Inspection,
                Description = "Earlier inspection",
                NextMaintenanceDate = new DateOnly(2026, 7, 10)
            },
            new ToolMaintenanceRecord
            {
                ToolId = primary.Id,
                MaintenanceDate = new DateOnly(2026, 7, 1),
                MaintenanceType = MaintenanceType.Cleaning,
                Description = "Cleaned",
                NextMaintenanceDate = new DateOnly(2026, 8, 1)
            },
            new ToolMaintenanceRecord
            {
                ToolId = secondary.Id,
                MaintenanceDate = new DateOnly(2026, 6, 1),
                MaintenanceType = MaintenanceType.Inspection,
                Description = "Inspected",
                NextMaintenanceDate = new DateOnly(2026, 9, 1)
            });
        await dbContext.SaveChangesAsync();

        return new QuerySeedResult(
            primary.Id,
            airbrushes.Id,
            iwata.Id,
            bench.Id);
    }

    private static async Task<MaintenanceDueSeedResult> SeedMaintenanceDueAsync(
        SqliteConnection connection)
    {
        await using var dbContext = CreateContext(connection);
        await dbContext.Database.EnsureCreatedAsync();

        var primaryCategory = new ToolCategory { Name = "Airbrushes" };
        var secondaryCategory = new ToolCategory { Name = "Power tools" };
        dbContext.ToolCategories.AddRange(primaryCategory, secondaryCategory);
        await dbContext.SaveChangesAsync();

        var overdue = CreateDueTool("Overdue airbrush", primaryCategory.Id);
        var dueToday = CreateDueTool("Due today compressor", primaryCategory.Id);
        var windowBoundary = CreateDueTool(
            "Window boundary drill",
            secondaryCategory.Id);
        var outsideWindow = CreateDueTool(
            "Outside window sander",
            secondaryCategory.Id);
        var trackingDisabled = CreateDueTool(
            "Tracking disabled cutter",
            primaryCategory.Id);
        trackingDisabled.IsMaintenanceTrackingEnabled = false;
        var noSchedule = CreateDueTool("No schedule knife", primaryCategory.Id);
        var staleSchedule = CreateDueTool(
            "Stale schedule saw",
            primaryCategory.Id);
        dbContext.Tools.AddRange(
            overdue,
            dueToday,
            windowBoundary,
            outsideWindow,
            trackingDisabled,
            noSchedule,
            staleSchedule);
        await dbContext.SaveChangesAsync();

        dbContext.ToolMaintenanceRecords.AddRange(
            CreateDueRecord(
                overdue.Id,
                MaintenanceType.Cleaning,
                new DateOnly(2026, 7, 28)),
            CreateDueRecord(
                dueToday.Id,
                MaintenanceType.Repair,
                new DateOnly(2026, 7, 29)),
            CreateDueRecord(
                windowBoundary.Id,
                MaintenanceType.Lubrication,
                new DateOnly(2026, 8, 28)),
            CreateDueRecord(
                outsideWindow.Id,
                MaintenanceType.Calibration,
                new DateOnly(2026, 8, 29)),
            CreateDueRecord(
                trackingDisabled.Id,
                MaintenanceType.Inspection,
                new DateOnly(2026, 7, 29)),
            new ToolMaintenanceRecord
            {
                ToolId = staleSchedule.Id,
                MaintenanceDate = new DateOnly(2026, 6, 1),
                MaintenanceType = MaintenanceType.Inspection,
                Description = "Stale due schedule",
                NextMaintenanceDate = new DateOnly(2026, 7, 29)
            },
            new ToolMaintenanceRecord
            {
                ToolId = staleSchedule.Id,
                MaintenanceDate = new DateOnly(2026, 7, 1),
                MaintenanceType = MaintenanceType.Cleaning,
                Description = "Active schedule outside the window",
                NextMaintenanceDate = new DateOnly(2026, 8, 29)
            });
        await dbContext.SaveChangesAsync();

        return new MaintenanceDueSeedResult(
            overdue.Id,
            dueToday.Id,
            windowBoundary.Id,
            secondaryCategory.Id);
    }

    private static Tool CreateDueTool(string name, int categoryId)
    {
        return new Tool
        {
            Name = name,
            ToolCategoryId = categoryId,
            IsMaintenanceTrackingEnabled = true
        };
    }

    private static ToolMaintenanceRecord CreateDueRecord(
        int toolId,
        MaintenanceType maintenanceType,
        DateOnly nextMaintenanceDate)
    {
        return new ToolMaintenanceRecord
        {
            ToolId = toolId,
            MaintenanceDate = new DateOnly(2026, 7, 1),
            MaintenanceType = maintenanceType,
            Description = "Scheduled maintenance",
            NextMaintenanceDate = nextMaintenanceDate
        };
    }

    private static async Task<ConsumableQuerySeedResult>
        SeedConsumableQueriesAsync(SqliteConnection connection)
    {
        await using var dbContext = CreateContext(connection);
        await dbContext.Database.EnsureCreatedAsync();

        var blades = new ConsumableCategory { Name = "Blades", SortOrder = 1 };
        var supplies = new ConsumableCategory
        {
            Name = "Painting Supplies",
            SortOrder = 2
        };
        var tamiya = new Manufacturer { Name = "Tamiya" };
        var vallejo = new Manufacturer { Name = "Vallejo" };
        var drawer = new StorageLocation { Name = "Drawer" };
        var shelf = new StorageLocation { Name = "Shelf" };
        var seller = new Seller { Name = "Hobby shop" };
        dbContext.AddRange(
            blades,
            supplies,
            tamiya,
            vallejo,
            drawer,
            shelf,
            seller);
        await dbContext.SaveChangesAsync();

        var exactLow = new Consumable
        {
            Name = "Precision blades",
            ConsumableCategoryId = blades.Id,
            ManufacturerId = tamiya.Id,
            ProductCode = "BL-1",
            Description = "Replacement scalpel blades",
            Notes = "Keep sharp",
            TrackingMode = ConsumableTrackingMode.ExactQuantity,
            CurrentQuantity = 1,
            QuantityUnit = ConsumableQuantityUnit.Packs,
            MinimumQuantity = 2,
            TargetQuantity = 5,
            StorageLocationId = drawer.Id,
            SellerId = seller.Id,
            ProductUrl = "https://example.test/blades",
            PurchaseDate = new DateOnly(2026, 1, 1),
            ExpirationDate = new DateOnly(2026, 8, 29)
        };
        var exactAtMinimum = new Consumable
        {
            Name = "Exact at minimum",
            ConsumableCategoryId = supplies.Id,
            ManufacturerId = vallejo.Id,
            TrackingMode = ConsumableTrackingMode.ExactQuantity,
            CurrentQuantity = 2,
            QuantityUnit = ConsumableQuantityUnit.Bottles,
            MinimumQuantity = 2,
            TargetQuantity = 4,
            StorageLocationId = shelf.Id,
            PurchaseDate = new DateOnly(2026, 2, 1),
            ExpirationDate = new DateOnly(2026, 7, 29)
        };
        var approximateLow = new Consumable
        {
            Name = "Approximate low supplies",
            ConsumableCategoryId = supplies.Id,
            TrackingMode = ConsumableTrackingMode.ApproximateLevel,
            ApproximateLevel = ConsumableApproximateLevel.Low,
            PackageSize = 100,
            PurchaseDate = new DateOnly(2026, 3, 1),
            ExpirationDate = new DateOnly(2026, 8, 28)
        };
        var outOfStock = new Consumable
        {
            Name = "Empty applicators",
            ConsumableCategoryId = supplies.Id,
            TrackingMode = ConsumableTrackingMode.ApproximateLevel,
            ApproximateLevel = ConsumableApproximateLevel.Empty,
            PurchaseDate = new DateOnly(2026, 4, 1),
            ExpirationDate = new DateOnly(2026, 7, 28)
        };
        var notTracked = new Consumable
        {
            Name = "Untracked gloves",
            ConsumableCategoryId = supplies.Id,
            TrackingMode = ConsumableTrackingMode.NotTracked,
            PurchaseDate = new DateOnly(2026, 5, 1)
        };
        dbContext.Consumables.AddRange(
            exactLow,
            exactAtMinimum,
            approximateLow,
            outOfStock,
            notTracked);
        await dbContext.SaveChangesAsync();

        return new ConsumableQuerySeedResult(
            exactLow.Id,
            exactAtMinimum.Id,
            approximateLow.Id,
            outOfStock.Id,
            notTracked.Id,
            blades.Id,
            tamiya.Id,
            drawer.Id);
    }

    private static WorkshopService CreateWorkshopService(
        IWorkshopStore workshopStore,
        TimeProvider timeProvider)
    {
        return new WorkshopService(
            workshopStore,
            new ModelKitManager.Tests.FakeLookupStore<Manufacturer>(),
            new ModelKitManager.Tests.FakeLookupStore<Seller>(),
            new ModelKitManager.Tests.FakeLookupStore<ToolCategory>(),
            new ModelKitManager.Tests.FakeLookupStore<ConsumableCategory>(),
            new ModelKitManager.Tests.FakeLookupStore<StorageLocation>(),
            new CurrencyOptions { LocalCurrency = "UAH" },
            timeProvider);
    }

    private static async Task AssertSingleDueFilterAsync(
        IWorkshopService service,
        MaintenanceDueQuery query,
        int expectedToolId)
    {
        var item = Assert.Single(await service.ListMaintenanceDueAsync(query));
        Assert.Equal(expectedToolId, item.ToolId);
    }

    private static void AssertIndex(
        Microsoft.EntityFrameworkCore.Metadata.IEntityType entityType,
        params string[] propertyNames)
    {
        Assert.Contains(
            entityType.GetIndexes(),
            index => index.Properties.Select(property => property.Name)
                .SequenceEqual(propertyNames));
    }

    private static void AssertDeleteBehavior<TDependent, TPrincipal>(
        Microsoft.EntityFrameworkCore.Metadata.IEntityType dependent,
        DeleteBehavior expected)
    {
        var foreignKey = dependent.GetForeignKeys().Single(
            candidate => candidate.DeclaringEntityType.ClrType == typeof(TDependent)
                && candidate.PrincipalEntityType.ClrType == typeof(TPrincipal));

        Assert.Equal(expected, foreignKey.DeleteBehavior);
    }

    private static async Task<bool> TableExistsAsync(
        SqliteConnection connection,
        string tableName)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name;";
        command.Parameters.AddWithValue("$name", tableName);

        return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _timestamp;

        public FixedTimeProvider(DateTimeOffset timestamp)
        {
            _timestamp = timestamp;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return _timestamp;
        }
    }

    private sealed class TestDbContextFactory : IDbContextFactory<ModelKitManagerDbContext>
    {
        private readonly DbContextOptions<ModelKitManagerDbContext> _options;

        public TestDbContextFactory(DbContextOptions<ModelKitManagerDbContext> options)
        {
            _options = options;
        }

        public ModelKitManagerDbContext CreateDbContext()
        {
            return new ModelKitManagerDbContext(
                _options,
                new FixedTimeProvider(FixedTimestamp));
        }

        public Task<ModelKitManagerDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(CreateDbContext());
        }
    }

    private sealed record QuerySeedResult(
        int PrimaryToolId,
        int PrimaryCategoryId,
        int PrimaryManufacturerId,
        int PrimaryStorageLocationId);

    private sealed record MaintenanceDueSeedResult(
        int OverdueToolId,
        int DueTodayToolId,
        int WindowBoundaryToolId,
        int SecondaryCategoryId);

    private sealed record ConsumableQuerySeedResult(
        int ExactLowId,
        int ExactAtMinimumId,
        int ApproximateLowId,
        int OutOfStockId,
        int NotTrackedId,
        int PrimaryCategoryId,
        int ManufacturerId,
        int StorageLocationId);
}
