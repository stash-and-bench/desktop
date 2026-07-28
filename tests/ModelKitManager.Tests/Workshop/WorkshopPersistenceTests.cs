using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Tests.Workshop;

public sealed class WorkshopPersistenceTests
{
    private static readonly DateTimeOffset FixedTimestamp =
        new(2026, 7, 29, 9, 30, 0, TimeSpan.Zero);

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
}
