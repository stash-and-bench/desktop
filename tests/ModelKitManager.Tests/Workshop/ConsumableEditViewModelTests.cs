using Avalonia;
using Avalonia.Media;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Domain.Entities;
using ModelKitManager.Domain.Enums;
using ModelKitManager.Infrastructure;
using ModelKitManager.Infrastructure.Persistence;
using SkiaSharp;

namespace ModelKitManager.Tests.Workshop;

public sealed class ConsumableEditViewModelTests
{
    [Fact]
    public void TrackingModeSwitching_PreservesInactiveValues()
    {
        var viewModel = new ConsumableEditViewModel(
            null!,
            null!,
            null!,
            null!,
            null!,
            new CurrencyOptions(),
            new StubLocalCurrencySettingsService())
        {
            CurrentQuantityText = "12",
            MinimumQuantityText = "3",
            TargetQuantityText = "20",
            PackageSizeText = "50"
        };
        viewModel.SelectedQuantityUnit = viewModel.QuantityUnits.First(
            unit => unit.QuantityUnit == ConsumableQuantityUnit.Pieces);
        viewModel.SelectedApproximateLevel = viewModel.ApproximateLevels.First(
            level =>
                level.ApproximateLevel == ConsumableApproximateLevel.Half);

        viewModel.SelectedTrackingMode = viewModel.TrackingModes.First(
            mode =>
                mode.TrackingMode == ConsumableTrackingMode.ExactQuantity);
        Assert.True(viewModel.IsExactQuantity);

        viewModel.SelectedTrackingMode = viewModel.TrackingModes.First(
            mode =>
                mode.TrackingMode == ConsumableTrackingMode.ApproximateLevel);
        Assert.True(viewModel.IsApproximateLevel);

        viewModel.SelectedTrackingMode = viewModel.TrackingModes.First(
            mode =>
                mode.TrackingMode == ConsumableTrackingMode.NotTracked);

        Assert.True(viewModel.IsNotTracked);
        Assert.Equal("12", viewModel.CurrentQuantityText);
        Assert.Equal("3", viewModel.MinimumQuantityText);
        Assert.Equal("20", viewModel.TargetQuantityText);
        Assert.Equal("50", viewModel.PackageSizeText);
        Assert.Equal(
            ConsumableQuantityUnit.Pieces,
            viewModel.SelectedQuantityUnit.QuantityUnit);
        Assert.Equal(
            ConsumableApproximateLevel.Half,
            viewModel.SelectedApproximateLevel.ApproximateLevel);
    }

    [Fact]
    public async Task CreateWithPhoto_PersistsPhoto_AndCancelReleasesTemporaryState()
    {
        using var environment = new TemporaryEnvironment();
        await using var services = CreateServices(environment);
        var photo = CreatePhoto(SKColors.CornflowerBlue);
        var picker = new StubPhotoPicker();
        var processor = new StubPhotoProcessor { Result = photo };
        var viewModel = CreateEditor(services, picker, processor);

        await viewModel.StartNewAsync();
        PopulateRequiredFields(viewModel, "Photo consumable");
        picker.NextContent = [1, 2, 3];
        await viewModel.SelectPhotoCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasPhotoPreview);
        Assert.True(viewModel.CanRemovePhoto);

        var savedId = 0;
        viewModel.Saved += (_, id) => savedId = id;
        await viewModel.SaveCommand.ExecuteAsync(null);

        Assert.True(savedId > 0);
        var stored = await services
            .GetRequiredService<IConsumablePhotoService>()
            .GetAsync(savedId);
        Assert.NotNull(stored);
        Assert.Equal(photo.Content, stored.Content);

        await viewModel.StartNewAsync();
        PopulateRequiredFields(viewModel, "Canceled consumable");
        picker.NextContent = [4, 5, 6];
        await viewModel.SelectPhotoCommand.ExecuteAsync(null);
        Assert.True(viewModel.CanRemovePhoto);

        var canceled = false;
        viewModel.CancelRequested += (_, _) => canceled = true;
        await viewModel.CancelCommand.ExecuteAsync(null);

        Assert.True(canceled);
        Assert.False(viewModel.HasPhotoPreview);
        Assert.False(viewModel.CanRemovePhoto);
        await using var dbContext = await services
            .GetRequiredService<
                Microsoft.EntityFrameworkCore.IDbContextFactory<
                    ModelKitManagerDbContext>>()
            .CreateDbContextAsync();
        Assert.False(
            await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions
                .AnyAsync(
                    dbContext.Consumables,
                    consumable => consumable.Name == "Canceled consumable"));
    }

    [Fact]
    public async Task EditPhotoStates_PreserveReplaceAndRemoveAsRequested()
    {
        using var environment = new TemporaryEnvironment();
        await using var services = CreateServices(environment);
        var workshop = services.GetRequiredService<IWorkshopService>();
        var categoryId = await GetCategoryIdAsync(services);
        var originalPhoto = CreatePhoto(SKColors.Orange);
        var created = await workshop.CreateConsumableAsync(
            new Consumable
            {
                Name = "Editable photo",
                ConsumableCategoryId = categoryId,
                TrackingMode = ConsumableTrackingMode.NotTracked
            },
            originalPhoto);
        var consumableId = created.Value!.Id;

        var picker = new StubPhotoPicker();
        var processor = new StubPhotoProcessor();
        var viewModel = CreateEditor(services, picker, processor);
        await viewModel.LoadForEditAsync(consumableId);
        viewModel.Name = "Unrelated edit";
        await viewModel.SaveCommand.ExecuteAsync(null);

        var photos = services.GetRequiredService<IConsumablePhotoService>();
        Assert.Equal(
            originalPhoto.Content,
            (await photos.GetAsync(consumableId))!.Content);

        var replacement = CreatePhoto(SKColors.ForestGreen);
        await viewModel.LoadForEditAsync(consumableId);
        processor.Result = replacement;
        picker.NextContent = [9];
        await viewModel.SelectPhotoCommand.ExecuteAsync(null);
        await viewModel.SaveCommand.ExecuteAsync(null);
        Assert.Equal(
            replacement.Content,
            (await photos.GetAsync(consumableId))!.Content);

        await viewModel.LoadForEditAsync(consumableId);
        viewModel.RemovePhotoCommand.Execute(null);
        await viewModel.SaveCommand.ExecuteAsync(null);
        Assert.Null(await photos.GetAsync(consumableId));
    }

    [Fact]
    public async Task FailedReplacement_PreservesStoredPhotoAndEditorPreview()
    {
        using var environment = new TemporaryEnvironment();
        await using var services = CreateServices(environment);
        var workshop = services.GetRequiredService<IWorkshopService>();
        var categoryId = await GetCategoryIdAsync(services);
        var originalPhoto = CreatePhoto(SKColors.Purple);
        var created = await workshop.CreateConsumableAsync(
            new Consumable
            {
                Name = "Preserved photo",
                ConsumableCategoryId = categoryId,
                TrackingMode = ConsumableTrackingMode.NotTracked
            },
            originalPhoto);

        var picker = new StubPhotoPicker { NextContent = [1] };
        var processor = new StubPhotoProcessor
        {
            Exception = new ConsumablePhotoProcessingException(
                ConsumablePhotoProcessingError.InvalidImage,
                "The replacement is corrupted.")
        };
        var viewModel = CreateEditor(services, picker, processor);
        await viewModel.LoadForEditAsync(created.Value!.Id);

        await viewModel.SelectPhotoCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasPhotoPreview);
        Assert.Contains(
            "The replacement is corrupted.",
            viewModel.PhotoValidationMessage);
        await viewModel.SaveCommand.ExecuteAsync(null);
        Assert.Equal(
            originalPhoto.Content,
            (await services
                .GetRequiredService<IConsumablePhotoService>()
                .GetAsync(created.Value.Id))!.Content);
    }

    private static ServiceProvider CreateServices(TemporaryEnvironment environment)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(environment.DatabasePath);
        var provider = services.BuildServiceProvider();
        provider
            .GetRequiredService<ModelKitManagerDatabaseInitializer>()
            .Initialize();
        return provider;
    }

    private static ConsumableEditViewModel CreateEditor(
        IServiceProvider services,
        StubPhotoPicker picker,
        StubPhotoProcessor processor)
    {
        return new ConsumableEditViewModel(
            services.GetRequiredService<IWorkshopService>(),
            services.GetRequiredService<IKitLookupService>(),
            services.GetRequiredService<IWorkshopLookupService>(),
            new StubDialogService(),
            services.GetRequiredService<ICurrencyConversionService>(),
            services.GetRequiredService<CurrencyOptions>(),
            new StubLocalCurrencySettingsService(),
            services.GetRequiredService<IConsumablePhotoService>(),
            processor,
            picker,
            new StubPhotoBitmapService());
    }

    private static void PopulateRequiredFields(
        ConsumableEditViewModel viewModel,
        string name)
    {
        viewModel.Name = name;
        viewModel.SelectedCategory = viewModel.Categories.First();
    }

    private static async Task<int> GetCategoryIdAsync(IServiceProvider services)
    {
        var factory = services.GetRequiredService<
            Microsoft.EntityFrameworkCore.IDbContextFactory<
                ModelKitManagerDbContext>>();
        await using var dbContext = await factory.CreateDbContextAsync();
        return await dbContext.ConsumableCategories
            .OrderBy(category => category.Id)
            .Select(category => category.Id)
            .FirstAsync();
    }

    private static ProcessedConsumablePhoto CreatePhoto(SKColor color)
    {
        using var bitmap = new SKBitmap(8, 6);
        bitmap.Erase(color);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var content = data.ToArray();
        return new ProcessedConsumablePhoto
        {
            Content = content,
            ThumbnailContent = content.ToArray(),
            ContentType = "image/png",
            Width = 8,
            Height = 6,
            ThumbnailWidth = 8,
            ThumbnailHeight = 6
        };
    }

    private sealed class StubPhotoPicker : IConsumablePhotoFileOpenService
    {
        public byte[]? NextContent { get; set; }

        public Task<ConsumablePhotoFileSelection?> SelectAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (NextContent is null)
            {
                return Task.FromResult<ConsumablePhotoFileSelection?>(null);
            }

            var content = NextContent;
            NextContent = null;
            return Task.FromResult<ConsumablePhotoFileSelection?>(
                new ConsumablePhotoFileSelection(
                    "test.png",
                    new MemoryStream(content, writable: false)));
        }
    }

    private sealed class StubPhotoProcessor : IConsumablePhotoProcessor
    {
        public ProcessedConsumablePhoto? Result { get; set; }

        public Exception? Exception { get; set; }

        public Task<ProcessedConsumablePhoto> ProcessAsync(
            Stream source,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Exception is not null)
            {
                return Task.FromException<ProcessedConsumablePhoto>(Exception);
            }

            return Task.FromResult(
                Result
                ?? throw new InvalidOperationException(
                    "A processed photo result was not configured."));
        }
    }

    private sealed class StubPhotoBitmapService
        : IConsumablePhotoBitmapService
    {
        public bool TryCreate(byte[] content, out IImage? image)
        {
            image = new StubImage();
            return true;
        }
    }

    private sealed class StubImage : IImage
    {
        public Size Size => new(8, 6);

        public void Draw(
            DrawingContext context,
            Rect sourceRect,
            Rect destRect)
        {
        }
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
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }
    }

    private sealed class StubLocalCurrencySettingsService
        : ILocalCurrencySettingsService
    {
        public IReadOnlyList<LocalCurrencyOption> AvailableCurrencies => [];

        public string CurrentCurrencyCode => "UAH";

        public event EventHandler<LocalCurrencyChangedEventArgs>?
            LocalCurrencyChanged;

        public ModelKitManager.Desktop.Configuration.SettingsPersistenceResult ApplyLocalCurrency(string currencyCode)
        {
            LocalCurrencyChanged?.Invoke(
                this,
                new LocalCurrencyChangedEventArgs(
                    CurrentCurrencyCode,
                    currencyCode));
            return ModelKitManager.Desktop.Configuration.SettingsPersistenceResult.Saved;
        }
    }
}
