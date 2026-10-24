using Microsoft.Extensions.DependencyInjection;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Infrastructure;
using SkiaSharp;

namespace ModelKitManager.Tests.Workshop;

public sealed class ConsumablePhotoProcessingTests
{
    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task ProcessAsync_AcceptsSupportedContentFormats(
        SKEncodedImageFormat sourceFormat)
    {
        var source = CreateImage(sourceFormat, 80, 60, transparent: false);

        var result = await ProcessAsync(source, new ConsumablePhotoOptions());

        Assert.Equal(80, result.Width);
        Assert.Equal(60, result.Height);
        Assert.NotEmpty(result.Content);
        Assert.NotEmpty(result.ThumbnailContent);
        Assert.Contains(
            result.ContentType,
            new[] { "image/jpeg", "image/png", "image/webp" });
        AssertDecodes(result.Content, result.Width, result.Height);
        AssertDecodes(
            result.ThumbnailContent,
            result.ThumbnailWidth,
            result.ThumbnailHeight);
    }

    [Fact]
    public async Task ProcessAsync_PreservesTransparentPng()
    {
        var source = CreateImage(
            SKEncodedImageFormat.Png,
            40,
            30,
            transparent: true);

        var result = await ProcessAsync(source, new ConsumablePhotoOptions());

        Assert.Equal("image/png", result.ContentType);
        using var main = SKBitmap.Decode(result.Content);
        using var thumbnail = SKBitmap.Decode(result.ThumbnailContent);
        Assert.Equal(120, main.GetPixel(0, 0).Alpha);
        Assert.Equal(120, thumbnail.GetPixel(0, 0).Alpha);
    }

    [Fact]
    public async Task ProcessAsync_RejectsUnsupportedFormat()
    {
        var gif = Convert.FromBase64String(
            "R0lGODlhAQABAIAAAAAAAP///ywAAAAAAQABAAACAUwAOw==");

        var exception = await Assert.ThrowsAsync<
            ConsumablePhotoProcessingException>(
            () => ProcessAsync(gif, new ConsumablePhotoOptions()));

        Assert.Equal(
            ConsumablePhotoProcessingError.UnsupportedFormat,
            exception.Error);
    }

    [Fact]
    public async Task ProcessAsync_RejectsCorruptedImage()
    {
        var exception = await Assert.ThrowsAsync<
            ConsumablePhotoProcessingException>(
            () => ProcessAsync(
                [0x89, 0x50, 0x4E, 0x47, 1, 2, 3, 4],
                new ConsumablePhotoOptions()));

        Assert.Equal(
            ConsumablePhotoProcessingError.InvalidImage,
            exception.Error);
    }

    [Fact]
    public async Task ProcessAsync_RejectsSourceOverConfiguredLimit()
    {
        var source = CreateImage(SKEncodedImageFormat.Png, 40, 40);
        var options = new ConsumablePhotoOptions
        {
            MaximumSourceFileSizeBytes = 100,
            MaximumStoredImageSizeBytes = 100,
            MaximumThumbnailSizeBytes = 100
        };

        var exception = await Assert.ThrowsAsync<
            ConsumablePhotoProcessingException>(
            () => ProcessAsync(source, options));

        Assert.Equal(
            ConsumablePhotoProcessingError.SourceTooLarge,
            exception.Error);
    }

    [Fact]
    public async Task ProcessAsync_RejectsPixelCountBeforeDecode()
    {
        var source = CreateImage(SKEncodedImageFormat.Jpeg, 20, 20);
        var options = new ConsumablePhotoOptions
        {
            MaximumSourcePixelCount = 399
        };

        var exception = await Assert.ThrowsAsync<
            ConsumablePhotoProcessingException>(
            () => ProcessAsync(source, options));

        Assert.Equal(
            ConsumablePhotoProcessingError.PixelCountTooLarge,
            exception.Error);
    }

    [Fact]
    public async Task ProcessAsync_ResizesWithoutUpscalingAndPreservesAspectRatio()
    {
        var large = CreateImage(SKEncodedImageFormat.Jpeg, 400, 300);
        var small = CreateImage(SKEncodedImageFormat.Jpeg, 120, 80);
        var options = new ConsumablePhotoOptions
        {
            MaximumStoredImageDimension = 192,
            ThumbnailMaximumDimension = 64
        };

        var resized = await ProcessAsync(large, options);
        var unchanged = await ProcessAsync(small, options);

        Assert.Equal(192, resized.Width);
        Assert.Equal(144, resized.Height);
        Assert.Equal(120, unchanged.Width);
        Assert.Equal(80, unchanged.Height);
        Assert.True(Math.Max(resized.ThumbnailWidth, resized.ThumbnailHeight) <= 64);
    }

    [Fact]
    public async Task ProcessAsync_AppliesExifOrientation()
    {
        var jpeg = CreateImage(SKEncodedImageFormat.Jpeg, 40, 20);
        var orientedJpeg = InsertExifOrientation(jpeg, orientation: 6);

        var result = await ProcessAsync(
            orientedJpeg,
            new ConsumablePhotoOptions());

        Assert.Equal(20, result.Width);
        Assert.Equal(40, result.Height);
    }

    [Fact]
    public async Task ProcessAsync_EnforcesStoredImageSize()
    {
        var source = CreateNoisyImage(SKEncodedImageFormat.Jpeg, 100, 100);
        var options = new ConsumablePhotoOptions
        {
            MaximumSourceFileSizeBytes = 1024 * 1024,
            MaximumStoredImageSizeBytes = 50,
            MaximumThumbnailSizeBytes = 50
        };

        var exception = await Assert.ThrowsAsync<
            ConsumablePhotoProcessingException>(
            () => ProcessAsync(source, options));

        Assert.Equal(
            ConsumablePhotoProcessingError.StoredImageTooLarge,
            exception.Error);
    }

    [Fact]
    public async Task ProcessAsync_EnforcesThumbnailSize()
    {
        var source = CreateImage(SKEncodedImageFormat.Jpeg, 80, 60);
        var options = new ConsumablePhotoOptions
        {
            MaximumThumbnailSizeBytes = 10
        };

        var exception = await Assert.ThrowsAsync<
            ConsumablePhotoProcessingException>(
            () => ProcessAsync(source, options));

        Assert.Equal(
            ConsumablePhotoProcessingError.ThumbnailFailed,
            exception.Error);
    }

    [Fact]
    public async Task ProcessAsync_ObservesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ProcessAsync(
                CreateImage(SKEncodedImageFormat.Jpeg, 20, 20),
                new ConsumablePhotoOptions(),
                cancellation.Token));
    }

    [Theory]
    [InlineData(nameof(ConsumablePhotoOptions.MaximumSourceFileSizeBytes))]
    [InlineData(nameof(ConsumablePhotoOptions.MaximumSourcePixelCount))]
    [InlineData(nameof(ConsumablePhotoOptions.MaximumStoredImageDimension))]
    [InlineData(nameof(ConsumablePhotoOptions.MaximumStoredImageSizeBytes))]
    [InlineData(nameof(ConsumablePhotoOptions.ThumbnailMaximumDimension))]
    [InlineData(nameof(ConsumablePhotoOptions.MaximumThumbnailSizeBytes))]
    public void OptionsValidator_RejectsNonPositiveValues(string propertyName)
    {
        var options = new ConsumablePhotoOptions();
        var property = typeof(ConsumablePhotoOptions).GetProperty(propertyName)!;
        property.SetValue(
            options,
            property.PropertyType == typeof(long)
                ? (object)0L
                : 0);

        Assert.Throws<InvalidOperationException>(
            () => ConsumablePhotoOptionsValidator.Validate(options));
    }

    [Fact]
    public void OptionsValidator_RejectsInvalidLimitRelationships()
    {
        var options = new ConsumablePhotoOptions
        {
            MaximumSourceFileSizeBytes = 100,
            MaximumStoredImageSizeBytes = 101,
            MaximumStoredImageDimension = 100,
            ThumbnailMaximumDimension = 101,
            MaximumThumbnailSizeBytes = 102
        };

        Assert.Throws<InvalidOperationException>(
            () => ConsumablePhotoOptionsValidator.Validate(options));
    }

    private static async Task<ProcessedConsumablePhoto> ProcessAsync(
        byte[] source,
        ConsumablePhotoOptions options,
        CancellationToken cancellationToken = default)
    {
        var rootPath = Path.Combine(
            Path.GetTempPath(),
            $"model-kit-photo-processor-{Guid.NewGuid():N}");
        Directory.CreateDirectory(rootPath);
        try
        {
            var services = new ServiceCollection();
            services.AddSingleton(options);
            services.AddInfrastructure(Path.Combine(rootPath, "test.db"));
            await using var provider = services.BuildServiceProvider();
            var processor =
                provider.GetRequiredService<IConsumablePhotoProcessor>();
            using var stream = new MemoryStream(source, writable: false);
            return await processor.ProcessAsync(stream, cancellationToken);
        }
        finally
        {
            Directory.Delete(rootPath, recursive: true);
        }
    }

    private static byte[] CreateImage(
        SKEncodedImageFormat format,
        int width,
        int height,
        bool transparent = false)
    {
        using var bitmap = new SKBitmap(
            new SKImageInfo(
                width,
                height,
                SKColorType.Bgra8888,
                transparent ? SKAlphaType.Premul : SKAlphaType.Opaque));
        bitmap.Erase(
            transparent
                ? new SKColor(40, 120, 200, 120)
                : new SKColor(40, 120, 200));
        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
    }

    private static byte[] CreateNoisyImage(
        SKEncodedImageFormat format,
        int width,
        int height)
    {
        using var bitmap = new SKBitmap(width, height);
        var random = new Random(29);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                bitmap.SetPixel(
                    x,
                    y,
                    new SKColor(
                        (byte)random.Next(256),
                        (byte)random.Next(256),
                        (byte)random.Next(256)));
            }
        }

        using var data = bitmap.Encode(format, 95);
        return data.ToArray();
    }

    private static void AssertDecodes(
        byte[] content,
        int expectedWidth,
        int expectedHeight)
    {
        using var stream = new MemoryStream(content, writable: false);
        using var codec = SKCodec.Create(stream);
        Assert.NotNull(codec);
        Assert.Equal(expectedWidth, codec.Info.Width);
        Assert.Equal(expectedHeight, codec.Info.Height);
    }

    private static byte[] InsertExifOrientation(byte[] jpeg, ushort orientation)
    {
        Assert.True(jpeg.Length > 2);
        Assert.Equal(0xFF, jpeg[0]);
        Assert.Equal(0xD8, jpeg[1]);

        byte[] app1 =
        [
            0xFF, 0xE1, 0x00, 0x22,
            0x45, 0x78, 0x69, 0x66, 0x00, 0x00,
            0x49, 0x49, 0x2A, 0x00,
            0x08, 0x00, 0x00, 0x00,
            0x01, 0x00,
            0x12, 0x01,
            0x03, 0x00,
            0x01, 0x00, 0x00, 0x00,
            (byte)orientation, (byte)(orientation >> 8), 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00
        ];

        var result = new byte[jpeg.Length + app1.Length];
        jpeg.AsSpan(0, 2).CopyTo(result);
        app1.CopyTo(result, 2);
        jpeg.AsSpan(2).CopyTo(result.AsSpan(2 + app1.Length));
        return result;
    }
}
