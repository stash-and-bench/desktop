using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application;
using ModelKitManager.Application.Backup;
using ModelKitManager.Application.Export;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Domain.ValueObjects;
using ModelKitManager.Infrastructure;
using ModelKitManager.Infrastructure.Persistence;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Tests.Workshop;

public sealed class WorkshopReleaseIntegrationTests
{
    private const string ExportMemo = "**Модель, 日本語**\nSecond line with \"quotes\"\n- raw Markdown";
    private static readonly DateTimeOffset FixedTimestamp =
        new(2026, 7, 29, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SummaryAndExcelExport_IncludeCompleteWorkshopData()
    {
        using var environment = new TemporaryDatabaseEnvironment();
        await using var services = CreateServices(environment);
        SeedCompleteDatabase(services);

        var workshop = services.GetRequiredService<IWorkshopService>();
        Assert.Equal(
            2,
            (await workshop.ListToolItemsAsync(
                new ToolListQuery { ActiveOnly = true })).Count);
        Assert.Single(
            await workshop.ListMaintenanceDueAsync(new MaintenanceDueQuery()));
        Assert.Single(
            await workshop.ListConsumableItemsAsync(
                new ConsumableListQuery
                {
                    StockState = ConsumableStockState.LowStock
                }));
        Assert.Single(
            await workshop.ListConsumableItemsAsync(
                new ConsumableListQuery
                {
                    StockState = ConsumableStockState.OutOfStock
                }));
        Assert.Single(
            await workshop.ListConsumableItemsAsync(
                new ConsumableListQuery
                {
                    ExpirationState = ConsumableExpirationState.Expired
                }));
        Assert.Single(
            await workshop.ListConsumableItemsAsync(
                new ConsumableListQuery
                {
                    ExpirationState =
                        ConsumableExpirationState.ExpiringSoon
                }));

        var reporting =
            services.GetRequiredService<IWorkshopReportingService>();
        var summary = await reporting.GetSummaryAsync();

        Assert.Equal(2, summary.ActiveToolCount);
        Assert.Equal(1, summary.MaintenanceDueToolCount);
        Assert.Equal(1, summary.BrokenToolCount);
        Assert.Equal(1, summary.LowStockConsumableCount);
        Assert.Equal(1, summary.OutOfStockConsumableCount);
        Assert.Equal(1, summary.ExpiredConsumableCount);
        Assert.Equal(1, summary.ExpiringSoonConsumableCount);

        var exporter = services.GetRequiredService<IModelKitExcelExporter>();
        var contents = await exporter.ExportAsync(CancellationToken.None);

        using var exportEnvironment = new ExportTestEnvironment();
        var savedPath = Path.Combine(exportEnvironment.RootPath, "Моделі та майстерня.xlsx");
        await File.WriteAllTextAsync(savedPath, "Previous export");
        var saved = await exportEnvironment.CreateService(savedPath).SaveAsync(
            contents, "snapshot.xlsx", ExportFileKind.Excel, null, default);
        Assert.True(saved.Saved);
        Assert.Equal(contents, await File.ReadAllBytesAsync(savedPath));

        // A failed replacement must preserve a complete, readable workbook, including every sheet.
        await Assert.ThrowsAsync<ExportFileSaveException>(() => exportEnvironment.CreateService(
            savedPath, new ExportFileSaveServiceTests.FailingFiles("commit")).SaveAsync(
            [1, 2, 3], "snapshot.xlsx", ExportFileKind.Excel, null, default));
        Assert.Equal(contents, await File.ReadAllBytesAsync(savedPath));
        using var package = System.IO.Compression.ZipFile.OpenRead(savedPath);
        Assert.DoesNotContain(package.Entries, entry => entry.FullName.StartsWith("xl/media/", StringComparison.Ordinal));

        using var stream = new MemoryStream(await File.ReadAllBytesAsync(savedPath));
        using var workbook = new XLWorkbook(stream);

        Assert.Equal(
            [
                "Model Kits",
                "Tools",
                "Tool Maintenance",
                "Consumables",
                "Tool Consumable Relationships",
                "Tool Categories",
                "Consumable Categories",
                "Storage Locations"
            ],
            workbook.Worksheets.Select(worksheet => worksheet.Name));

        var modelKits = workbook.Worksheet("Model Kits");
        Assert.Equal("Workshop test kit", modelKits.Cell(2, 1).GetString());
        Assert.Equal(ExportMemo, modelKits.Cell(2, 17).GetString());

        var tools = workbook.Worksheet("Tools");
        Assert.Equal("Id", tools.Cell(1, 1).GetString());
        Assert.Equal("Airbrush", tools.Cell(2, 2).GetString());
        Assert.Equal("Yes", tools.Cell(2, 17).GetString());
        Assert.Equal(ExportMemo, tools.Cell(2, 20).GetString());

        var maintenance = workbook.Worksheet("Tool Maintenance");
        Assert.Equal("Airbrush", maintenance.Cell(2, 3).GetString());
        Assert.Equal("Cleaning", maintenance.Cell(2, 5).GetString());
        Assert.Equal(ExportMemo, maintenance.Cell(2, 12).GetString());

        var consumables = workbook.Worksheet("Consumables");
        Assert.Equal("Airbrush Cleaner", consumables.Cell(2, 2).GetString());
        Assert.Equal("Low stock", consumables.Cell(2, 12).GetString());
        Assert.True(consumables.Cell(2, 21).GetBoolean());
        Assert.Equal("image/jpeg", consumables.Cell(2, 22).GetString());
        Assert.Equal(320, consumables.Cell(2, 23).GetValue<int>());
        Assert.Equal(240, consumables.Cell(2, 24).GetValue<int>());
        Assert.Equal(4, consumables.Cell(2, 25).GetValue<int>());
        Assert.Equal("Expiring soon", consumables.Cell(2, 19).GetString());
        Assert.Equal(ExportMemo, consumables.Cell(2, 20).GetString());

        var relationships =
            workbook.Worksheet("Tool Consumable Relationships");
        Assert.Equal("Airbrush", relationships.Cell(2, 2).GetString());
        Assert.Equal("Airbrush Cleaner", relationships.Cell(2, 4).GetString());
        Assert.Equal("Required", relationships.Cell(2, 5).GetString());
        Assert.Equal(ExportMemo, relationships.Cell(2, 6).GetString());

        var storageLocations = workbook.Worksheet("Storage Locations");
        Assert.Equal("Workbench drawer", storageLocations.Cell(2, 2).GetString());

        await using var db = await services.GetRequiredService<IDbContextFactory<ModelKitManagerDbContext>>().CreateDbContextAsync();
        var toolId = await db.Tools.Where(tool => tool.Name == "Airbrush").Select(tool => tool.Id).SingleAsync();
        var consumableId = await db.Consumables.Where(item => item.Name == "Airbrush Cleaner").Select(item => item.Id).SingleAsync();
        Assert.Equal(toolId, tools.Cell(2, 1).GetValue<int>());
        Assert.Equal(toolId, maintenance.Cell(2, 2).GetValue<int>());
        Assert.Equal(await db.ToolMaintenanceRecords.Select(record => record.Id).SingleAsync(), maintenance.Cell(2, 1).GetValue<int>());
        Assert.Equal(consumableId, consumables.Cell(2, 1).GetValue<int>());
        Assert.Equal(toolId, relationships.Cell(2, 1).GetValue<int>());
        Assert.Equal(consumableId, relationships.Cell(2, 3).GetValue<int>());
        Assert.Equal(await db.StorageLocations.Select(location => location.Id).SingleAsync(), storageLocations.Cell(2, 1).GetValue<int>());
        Assert.Equal(await db.ToolCategories.OrderBy(category => category.Id).Select(category => category.Id).ToArrayAsync(),
            workbook.Worksheet("Tool Categories").RowsUsed().Skip(1).Select(row => row.Cell(1).GetValue<int>()).Order().ToArray());
        Assert.Equal(await db.ConsumableCategories.OrderBy(category => category.Id).Select(category => category.Id).ToArrayAsync(),
            workbook.Worksheet("Consumable Categories").RowsUsed().Skip(1).Select(row => row.Cell(1).GetValue<int>()).Order().ToArray());

        var csvContents = await services.GetRequiredService<IModelKitCsvExporter>().ExportAsync(default);
        var csvPath = Path.Combine(exportEnvironment.RootPath, "Моделі.csv");
        await exportEnvironment.CreateService(csvPath).SaveAsync(csvContents, "snapshot.csv", ExportFileKind.Csv, null, default);
        Assert.Equal(new byte[] { 0xef, 0xbb, 0xbf }, csvContents[..3]);
        using var csv = new CsvHelper.CsvReader(new StreamReader(csvPath), System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(csv.Read());
        csv.ReadHeader();
        Assert.Equal(modelKits.Row(1).CellsUsed().Select(cell => cell.GetString()).ToArray(), csv.HeaderRecord);
        Assert.True(csv.Read());
        Assert.Equal("Workshop test kit", csv.GetField("Name"));
        Assert.Equal(ExportMemo, csv.GetField("Notes"));
        Assert.False(csv.Read()); // A quoted multiline memo is still one kit record.
    }

    [Fact]
    public async Task BackupAndRestore_PreserveModelKitAndEveryWorkshopTable()
    {
        using var environment = new TemporaryDatabaseEnvironment();
        await using var services = CreateServices(environment);
        SeedCompleteDatabase(services);

        var backupService =
            services.GetRequiredService<IDatabaseBackupService>();
        var backup = await backupService.BackupAsync(CancellationToken.None);

        Assert.True(backup.Succeeded, backup.Message);
        Assert.NotNull(backup.BackupPath);

        var factory =
            services.GetRequiredService<
                IDbContextFactory<ModelKitManagerDbContext>>();
        await using (var dbContext =
            await factory.CreateDbContextAsync())
        {
            dbContext.ModelKits.RemoveRange(dbContext.ModelKits);
            dbContext.Tools.RemoveRange(dbContext.Tools);
            dbContext.Consumables.RemoveRange(dbContext.Consumables);
            await dbContext.SaveChangesAsync();
        }

        var restoreService =
            services.GetRequiredService<IDatabaseRestoreService>();
        var restore = await restoreService.RestoreAsync(
            backup.BackupPath!,
            CancellationToken.None);

        Assert.True(restore.Success, restore.ErrorMessage);
        Assert.True(restore.RestartRequired);
        Assert.Throws<InvalidOperationException>(() => factory.CreateDbContext());
        await using var restarted = CreateServices(environment);
        await using var restored = await restarted.GetRequiredService<IDbContextFactory<ModelKitManagerDbContext>>().CreateDbContextAsync();
        Assert.Equal(1, await restored.ModelKits.CountAsync());
        Assert.Equal(3, await restored.Tools.CountAsync());
        Assert.Equal(1, await restored.ToolMaintenanceRecords.CountAsync());
        Assert.Equal(2, await restored.Consumables.CountAsync());
        var restoredPhoto = await restored.ConsumablePhotos.SingleAsync();
        Assert.Equal([1, 2, 3, 4], restoredPhoto.Content);
        Assert.Equal([5, 6], restoredPhoto.ThumbnailContent);
        Assert.Equal(1, await restored.ToolConsumables.CountAsync());
        Assert.True(await restored.ToolCategories.AnyAsync());
        Assert.True(await restored.ConsumableCategories.AnyAsync());
        Assert.Equal(1, await restored.StorageLocations.CountAsync());
    }

    [Fact]
    public async Task RestoredPreWorkshopDatabase_MigratesSafelyOnInitialization()
    {
        using var environment = new TemporaryDatabaseEnvironment();
        await using var services = CreateServices(environment);

        var preWorkshopPath =
            Path.Combine(environment.RootPath, "pre-workshop.db");
        var options = new DbContextOptionsBuilder<ModelKitManagerDbContext>()
            .UseSqlite(
                ModelKitManagerDatabase.CreateConnectionString(
                    preWorkshopPath))
            .Options;

        await using (var preWorkshop =
            new ModelKitManagerDbContext(
                options,
                new FixedTimeProvider(FixedTimestamp)))
        {
            var migrator = preWorkshop.Database.GetService<IMigrator>();
            await migrator.MigrateAsync(
                "20260603070215_AlignLocalCurrencyColumns");
            preWorkshop.ModelKits.Add(
                new ModelKit
                {
                    Name = "Pre-Workshop kit",
                    Status = KitStatus.Owned
                });
            await preWorkshop.SaveChangesAsync();
        }

        SqliteConnection.ClearAllPools();

        var restoreService =
            services.GetRequiredService<IDatabaseRestoreService>();
        var restore = await restoreService.RestoreAsync(
            preWorkshopPath,
            CancellationToken.None);

        Assert.True(restore.Success, restore.ErrorMessage);

        await using var restarted = CreateServices(environment);
        restarted
            .GetRequiredService<ModelKitManagerDatabaseInitializer>()
            .Initialize();

        var factory =
            restarted.GetRequiredService<
                IDbContextFactory<ModelKitManagerDbContext>>();
        await using var migrated = await factory.CreateDbContextAsync();

        Assert.Equal(
            "Pre-Workshop kit",
            (await migrated.ModelKits.SingleAsync()).Name);
        Assert.True(
            await migrated.Database
                .SqlQueryRaw<int>(
                    """
                    SELECT COUNT(*) AS "Value"
                    FROM sqlite_master
                    WHERE type = 'table' AND name = 'Tools'
                    """)
                .SingleAsync() > 0);
        Assert.True(await migrated.ToolCategories.AnyAsync());
        Assert.True(await migrated.ConsumableCategories.AnyAsync());
    }

    [Fact]
    public async Task Restore_InvalidDatabase_ReturnsFriendlyFailure()
    {
        using var environment = new TemporaryDatabaseEnvironment();
        await using var services = CreateServices(environment);

        var invalidPath = Path.Combine(environment.RootPath, "invalid.db");
        await File.WriteAllTextAsync(invalidPath, "not a database");

        var restoreService =
            services.GetRequiredService<IDatabaseRestoreService>();
        var result = await restoreService.RestoreAsync(
            invalidPath,
            CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(
            "Selected backup file does not look like a SQLite database.",
            result.ErrorMessage);
    }

    private static ServiceProvider CreateServices(
        TemporaryDatabaseEnvironment environment)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(
            new FixedTimeProvider(FixedTimestamp));
        services.AddSingleton(
            new DatabaseBackupOptions
            {
                FallbackBackupFolder = environment.BackupPath,
                UseOneDriveWhenAvailable = false
            });
        services.AddApplication();
        services.AddInfrastructure(environment.DatabasePath);

        var provider = services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });
        provider
            .GetRequiredService<ModelKitManagerDatabaseInitializer>()
            .Initialize();

        return provider;
    }

    private static void SeedCompleteDatabase(IServiceProvider services)
    {
        var factory =
            services.GetRequiredService<
                IDbContextFactory<ModelKitManagerDbContext>>();
        using var dbContext = factory.CreateDbContext();

        var toolCategory = dbContext.ToolCategories
            .OrderBy(category => category.Id)
            .First();
        var consumableCategory = dbContext.ConsumableCategories
            .OrderBy(category => category.Id)
            .First();
        var storageLocation =
            new StorageLocation
            {
                Name = "Workbench drawer",
                Description = "Primary Workshop storage",
                SortOrder = 1,
                IsActive = true
            };

        var airbrush =
            new Tool
            {
                Name = "Airbrush",
                ToolCategoryId = toolCategory.Id,
                Quantity = 1,
                Status = ToolStatus.Available,
                Condition = ToolCondition.Excellent,
                StorageLocation = storageLocation,
                OriginalCostAmount = 120m,
                OriginalCostCurrency = CurrencyCode.Parse("USD"),
                IsMaintenanceTrackingEnabled = true,
                ProductUrl = "https://example.com/airbrush",
                Notes = ExportMemo
            };
        var brokenTool =
            new Tool
            {
                Name = "Broken Drill",
                ToolCategoryId = toolCategory.Id,
                Quantity = 1,
                Status = ToolStatus.Broken,
                Condition = ToolCondition.Damaged
            };
        var retiredTool =
            new Tool
            {
                Name = "Retired Cutter",
                ToolCategoryId = toolCategory.Id,
                Quantity = 1,
                Status = ToolStatus.Retired,
                Condition = ToolCondition.Worn
            };

        airbrush.MaintenanceRecords.Add(
            new ToolMaintenanceRecord
            {
                MaintenanceDate = new DateOnly(2026, 7, 20),
                MaintenanceType = MaintenanceType.Cleaning,
                Description = "Deep clean",
                OriginalCostAmount = 5m,
                OriginalCostCurrency = CurrencyCode.Parse("USD"),
                PerformedBy = "Owner",
                NextMaintenanceDate = new DateOnly(2026, 8, 5),
                Notes = ExportMemo
            });

        var lowStock =
            new Consumable
            {
                Name = "Airbrush Cleaner",
                ConsumableCategoryId = consumableCategory.Id,
                TrackingMode = ConsumableTrackingMode.ExactQuantity,
                CurrentQuantity = 1m,
                MinimumQuantity = 2m,
                TargetQuantity = 5m,
                QuantityUnit = ConsumableQuantityUnit.Bottles,
                ExpirationDate = new DateOnly(2026, 8, 5),
                StorageLocation = storageLocation,
                Notes = ExportMemo
            };
        lowStock.Photo = new ConsumablePhoto
        {
            Content = [1, 2, 3, 4],
            ThumbnailContent = [5, 6],
            ContentType = "image/jpeg",
            Width = 320,
            Height = 240,
            ContentLength = 4,
            ThumbnailWidth = 64,
            ThumbnailHeight = 48,
            ThumbnailContentLength = 2
        };
        var outOfStock =
            new Consumable
            {
                Name = "Expired Filter",
                ConsumableCategoryId = consumableCategory.Id,
                TrackingMode = ConsumableTrackingMode.ExactQuantity,
                CurrentQuantity = 0m,
                MinimumQuantity = 1m,
                QuantityUnit = ConsumableQuantityUnit.Pieces,
                ExpirationDate = new DateOnly(2026, 7, 28)
            };

        airbrush.ToolConsumables.Add(
            new ToolConsumable
            {
                Consumable = lowStock,
                RelationshipType =
                    ToolConsumableRelationshipType.Required,
                Notes = ExportMemo
            });

        dbContext.ModelKits.Add(
            new ModelKit
            {
                Name = "Workshop test kit",
                Status = KitStatus.Owned,
                Notes = ExportMemo
            });
        dbContext.Tools.AddRange(airbrush, brokenTool, retiredTool);
        dbContext.Consumables.Add(outOfStock);
        dbContext.SaveChanges();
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

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class TemporaryDatabaseEnvironment : IDisposable
    {
        public TemporaryDatabaseEnvironment()
        {
            RootPath = Path.Combine(
                Path.GetTempPath(),
                "ModelKitManager.Tests",
                Guid.NewGuid().ToString("N"));
            BackupPath = Path.Combine(RootPath, "Backups");
            DatabasePath = Path.Combine(RootPath, "active.db");
            Directory.CreateDirectory(RootPath);
        }

        public string RootPath { get; }

        public string BackupPath { get; }

        public string DatabasePath { get; }

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
    }
}
