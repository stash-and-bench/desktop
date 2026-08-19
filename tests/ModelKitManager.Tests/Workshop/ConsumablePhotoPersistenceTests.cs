using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Infrastructure;
using ModelKitManager.Infrastructure.Persistence;

namespace ModelKitManager.Tests.Workshop;

public sealed class ConsumablePhotoPersistenceTests
{
    private static readonly DateTimeOffset InitialTimestamp =
        new(2026, 7, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ConsumablePhotoLifecycle_IsAtomicFocusedAndOneToOne()
    {
        using var environment = new TemporaryEnvironment();
        var timeProvider = new MutableTimeProvider(InitialTimestamp);
        await using var services = CreateServices(environment, timeProvider);
        var workshop = services.GetRequiredService<IWorkshopService>();
        var photos = services.GetRequiredService<IConsumablePhotoService>();
        var categoryId = await GetCategoryIdAsync(services);

        var withoutPhoto = await workshop.CreateConsumableAsync(
            CreateConsumable("No photo", categoryId));
        Assert.True(withoutPhoto.IsSuccess);
        Assert.Null(await photos.GetAsync(withoutPhoto.Value!.Id));

        var created = await workshop.CreateConsumableAsync(
            CreateConsumable("With photo", categoryId),
            CreatePhoto([1, 2, 3], [4, 5]));
        Assert.True(created.IsSuccess);
        var consumableId = created.Value!.Id;

        var stored = await photos.GetAsync(consumableId);
        Assert.NotNull(stored);
        Assert.Equal([1, 2, 3], stored.Content);
        Assert.Equal(InitialTimestamp, stored.CreatedAt);
        Assert.Equal(InitialTimestamp, stored.UpdatedAt);

        var thumbnail = await photos.GetThumbnailAsync(consumableId);
        Assert.NotNull(thumbnail);
        Assert.Equal([4, 5], thumbnail.Content);
        Assert.Equal(32, thumbnail.Width);
        Assert.Equal(24, thumbnail.Height);

        var listItem = Assert.Single(
            await workshop.ListConsumableItemsAsync(),
            item => item.Id == consumableId);
        Assert.True(listItem.HasPhoto);

        var unchanged = await workshop.GetConsumableAsync(consumableId);
        Assert.NotNull(unchanged);
        unchanged.Name = "Unrelated edit";
        Assert.True(
            (await workshop.UpdateConsumableAsync(
                consumableId,
                unchanged,
                ConsumablePhotoChange.Unchanged)).IsSuccess);
        Assert.Equal([1, 2, 3], (await photos.GetAsync(consumableId))!.Content);

        timeProvider.Timestamp = InitialTimestamp.AddMinutes(5);
        var replacement = CreatePhoto([9, 8, 7, 6], [5, 4, 3]);
        var replaced = await workshop.UpdateConsumableAsync(
            consumableId,
            unchanged,
            ConsumablePhotoChange.Replace(replacement));
        Assert.True(replaced.IsSuccess);

        var updatedPhoto = await photos.GetAsync(consumableId);
        Assert.NotNull(updatedPhoto);
        Assert.Equal([9, 8, 7, 6], updatedPhoto.Content);
        Assert.Equal(InitialTimestamp, updatedPhoto.CreatedAt);
        Assert.Equal(timeProvider.Timestamp, updatedPhoto.UpdatedAt);

        await using (var dbContext = await GetFactory(services).CreateDbContextAsync())
        {
            Assert.Equal(
                1,
                await dbContext.ConsumablePhotos.CountAsync(
                    photo => photo.ConsumableId == consumableId));
        }

        var removed = await workshop.UpdateConsumableAsync(
            consumableId,
            unchanged,
            ConsumablePhotoChange.Remove);
        Assert.True(removed.IsSuccess);
        Assert.Null(await photos.GetAsync(consumableId));

        await photos.RemoveAsync(consumableId);
        Assert.Null(await photos.GetAsync(consumableId));
    }

    [Fact]
    public async Task PhotoPrimaryKeyRejectsDuplicateAndConsumableDeleteCascades()
    {
        using var environment = new TemporaryEnvironment();
        await using var services = CreateServices(
            environment,
            new MutableTimeProvider(InitialTimestamp));
        var workshop = services.GetRequiredService<IWorkshopService>();
        var categoryId = await GetCategoryIdAsync(services);
        var created = await workshop.CreateConsumableAsync(
            CreateConsumable("Cascade photo", categoryId),
            CreatePhoto([1], [2]));
        var consumableId = created.Value!.Id;

        await using (var duplicateContext =
            await GetFactory(services).CreateDbContextAsync())
        {
            duplicateContext.ConsumablePhotos.Add(
                new ConsumablePhoto
                {
                    ConsumableId = consumableId,
                    Content = [3],
                    ThumbnailContent = [4],
                    ContentType = "image/jpeg",
                    Width = 1,
                    Height = 1,
                    ContentLength = 1,
                    ThumbnailWidth = 1,
                    ThumbnailHeight = 1,
                    ThumbnailContentLength = 1
                });
            await Assert.ThrowsAsync<DbUpdateException>(
                () => duplicateContext.SaveChangesAsync());
        }

        Assert.True(await workshop.DeleteConsumableAsync(consumableId));
        await using var verification =
            await GetFactory(services).CreateDbContextAsync();
        Assert.False(
            await verification.ConsumablePhotos.AnyAsync(
                photo => photo.ConsumableId == consumableId));
    }

    [Fact]
    public async Task InvalidProcessedPhoto_DoesNotCreateConsumable()
    {
        using var environment = new TemporaryEnvironment();
        await using var services = CreateServices(
            environment,
            new MutableTimeProvider(InitialTimestamp));
        var workshop = services.GetRequiredService<IWorkshopService>();
        var categoryId = await GetCategoryIdAsync(services);
        var invalid = CreatePhoto([], [1]);

        await Assert.ThrowsAsync<ArgumentException>(
            () => workshop.CreateConsumableAsync(
                CreateConsumable("Must not persist", categoryId),
                invalid));

        await using var verification =
            await GetFactory(services).CreateDbContextAsync();
        Assert.False(
            await verification.Consumables.AnyAsync(
                consumable => consumable.Name == "Must not persist"));
    }

    [Fact]
    public async Task AddConsumablePhotosMigration_PreservesPrePhotoConsumables()
    {
        using var environment = new TemporaryEnvironment();
        var options = new DbContextOptionsBuilder<ModelKitManagerDbContext>()
            .UseSqlite(
                ModelKitManagerDatabase.CreateConnectionString(
                    environment.DatabasePath))
            .Options;
        var timeProvider = new MutableTimeProvider(InitialTimestamp);

        await using (var prePhoto =
            new ModelKitManagerDbContext(options, timeProvider))
        {
            var migrator = prePhoto.Database.GetService<IMigrator>();
            await migrator.MigrateAsync(
                "20260728223703_AddWorkshopFoundation");
            var category = new ConsumableCategory
            {
                Name = "Pre-photo category",
                IsActive = true
            };
            prePhoto.ConsumableCategories.Add(category);
            await prePhoto.SaveChangesAsync();
            prePhoto.Consumables.Add(
                CreateConsumable("Pre-photo consumable", category.Id));
            await prePhoto.SaveChangesAsync();
        }

        await using (var migrated =
            new ModelKitManagerDbContext(options, timeProvider))
        {
            await migrated.Database.MigrateAsync();
            Assert.Equal(
                "Pre-photo consumable",
                (await migrated.Consumables.SingleAsync()).Name);
            Assert.Empty(await migrated.ConsumablePhotos.ToArrayAsync());
            Assert.Equal(
                1,
                await migrated.Database
                    .SqlQueryRaw<int>(
                        """
                        SELECT COUNT(*) AS "Value"
                        FROM sqlite_master
                        WHERE type = 'table' AND name = 'ConsumablePhotos'
                        """)
                    .SingleAsync());
        }
    }

    private static ServiceProvider CreateServices(
        TemporaryEnvironment environment,
        MutableTimeProvider timeProvider)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(timeProvider);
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

    private static async Task<int> GetCategoryIdAsync(IServiceProvider services)
    {
        await using var dbContext =
            await GetFactory(services).CreateDbContextAsync();
        return await dbContext.ConsumableCategories
            .OrderBy(category => category.Id)
            .Select(category => category.Id)
            .FirstAsync();
    }

    private static IDbContextFactory<ModelKitManagerDbContext> GetFactory(
        IServiceProvider services)
    {
        return services.GetRequiredService<
            IDbContextFactory<ModelKitManagerDbContext>>();
    }

    private static Consumable CreateConsumable(string name, int categoryId)
    {
        return new Consumable
        {
            Name = name,
            ConsumableCategoryId = categoryId,
            TrackingMode = ConsumableTrackingMode.NotTracked
        };
    }

    private static ProcessedConsumablePhoto CreatePhoto(
        byte[] content,
        byte[] thumbnail)
    {
        return new ProcessedConsumablePhoto
        {
            Content = content,
            ThumbnailContent = thumbnail,
            ContentType = "image/jpeg",
            Width = 160,
            Height = 120,
            ThumbnailWidth = 32,
            ThumbnailHeight = 24
        };
    }

    private sealed class MutableTimeProvider : TimeProvider
    {
        public MutableTimeProvider(DateTimeOffset timestamp)
        {
            Timestamp = timestamp;
        }

        public DateTimeOffset Timestamp { get; set; }

        public override DateTimeOffset GetUtcNow() => Timestamp;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class TemporaryEnvironment : IDisposable
    {
        public TemporaryEnvironment()
        {
            RootPath = Path.Combine(
                Path.GetTempPath(),
                "ModelKitManager.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
            DatabasePath = Path.Combine(RootPath, "test.db");
        }

        public string RootPath { get; }

        public string DatabasePath { get; }

        public void Dispose()
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
    }
}
