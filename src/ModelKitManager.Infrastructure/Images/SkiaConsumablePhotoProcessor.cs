using System.Buffers;
using ModelKitManager.Application.ConsumablePhotos;
using SkiaSharp;

namespace ModelKitManager.Infrastructure.Images;

internal sealed class SkiaConsumablePhotoProcessor : IConsumablePhotoProcessor
{
    private const int ThumbnailLossyQuality = 80;

    private static readonly int[] MainLossyQualities =
        [85, 75, 65, 55, 45, 35];
    private static readonly int[] ThumbnailLossyQualities =
        [80, 70, 60, 50, 40, 30, 20];
    private static readonly SKSamplingOptions ResizeSampling =
        new(SKCubicResampler.Mitchell);

    private readonly ConsumablePhotoOptions _options;

    public SkiaConsumablePhotoProcessor(ConsumablePhotoOptions options)
    {
        ConsumablePhotoOptionsValidator.Validate(options);
        _options = options;
    }

    public async Task<ProcessedConsumablePhoto> ProcessAsync(
        Stream source,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead)
        {
            throw new ArgumentException("The source stream must be readable.", nameof(source));
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourceBytes = await ReadSourceAsync(source, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            using var sourceStream = new MemoryStream(
                sourceBytes,
                writable: false);
            using var codec = SKCodec.Create(sourceStream, out var codecResult);
            if (codec is null)
            {
                throw new ConsumablePhotoProcessingException(
                    ConsumablePhotoProcessingError.InvalidImage,
                    codecResult == SKCodecResult.Unimplemented
                        ? "The selected file uses an unsupported image format."
                        : "The selected file is not a valid JPEG, PNG, or WebP image.");
            }

            ValidateCodec(codec);
            cancellationToken.ThrowIfCancellationRequested();

            using var decoded = Decode(codec);
            using var oriented = ApplyOrientation(decoded, codec.EncodedOrigin);
            using var mainBitmap = ResizeToFit(
                oriented,
                _options.MaximumStoredImageDimension);
            cancellationToken.ThrowIfCancellationRequested();

            var preserveTransparency =
                codec.EncodedFormat == SKEncodedImageFormat.Png
                && codec.Info.AlphaType != SKAlphaType.Opaque;
            var mainEncoding = EncodeMain(mainBitmap, preserveTransparency);

            using var thumbnailBitmap = ResizeToFit(
                mainBitmap,
                _options.ThumbnailMaximumDimension);
            var thumbnailEncoding = EncodeThumbnail(
                thumbnailBitmap,
                mainEncoding.Format,
                mainEncoding.Quality);

            if (thumbnailEncoding is null
                && mainEncoding.Format == SKEncodedImageFormat.Png)
            {
                mainEncoding = EncodeLossyWithinLimit(
                    mainBitmap,
                    SKEncodedImageFormat.Webp,
                    MainLossyQualities,
                    _options.MaximumStoredImageSizeBytes,
                    ConsumablePhotoProcessingError.StoredImageTooLarge,
                    "The processed photo remains larger than the configured stored-image limit.");
                thumbnailEncoding = EncodeThumbnail(
                    thumbnailBitmap,
                    mainEncoding.Format,
                    mainEncoding.Quality);
            }

            if (thumbnailEncoding is null)
            {
                throw new ConsumablePhotoProcessingException(
                    ConsumablePhotoProcessingError.ThumbnailFailed,
                    "The photo thumbnail could not be reduced to the configured size limit.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new ProcessedConsumablePhoto
            {
                Content = mainEncoding.Content,
                ThumbnailContent = thumbnailEncoding.Content,
                ContentType = ToContentType(mainEncoding.Format),
                Width = mainBitmap.Width,
                Height = mainBitmap.Height,
                ThumbnailWidth = thumbnailBitmap.Width,
                ThumbnailHeight = thumbnailBitmap.Height
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (ConsumablePhotoProcessingException)
        {
            throw;
        }
        catch (OutOfMemoryException ex)
        {
            throw new ConsumablePhotoProcessingException(
                ConsumablePhotoProcessingError.InsufficientMemory,
                "There is not enough memory to process this photo safely.",
                ex);
        }
        catch (Exception ex) when (ex is not IOException)
        {
            throw new ConsumablePhotoProcessingException(
                ConsumablePhotoProcessingError.InvalidImage,
                "The selected image is corrupted or could not be processed.",
                ex);
        }
    }

    private async Task<byte[]> ReadSourceAsync(
        Stream source,
        CancellationToken cancellationToken)
    {
        if (source.CanSeek
            && source.Length - source.Position
            > _options.MaximumSourceFileSizeBytes)
        {
            throw SourceTooLarge();
        }

        using var destination = new MemoryStream();
        var buffer = ArrayPool<byte>.Shared.Rent(81_920);
        try
        {
            var totalRead = 0;
            while (true)
            {
                var read = await source.ReadAsync(
                    buffer.AsMemory(0, buffer.Length),
                    cancellationToken);
                if (read == 0)
                {
                    break;
                }

                totalRead += read;
                if (totalRead > _options.MaximumSourceFileSizeBytes)
                {
                    throw SourceTooLarge();
                }

                await destination.WriteAsync(
                    buffer.AsMemory(0, read),
                    cancellationToken);
            }

            return destination.ToArray();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private ConsumablePhotoProcessingException SourceTooLarge()
    {
        return new ConsumablePhotoProcessingException(
            ConsumablePhotoProcessingError.SourceTooLarge,
            $"The selected file exceeds the configured "
            + $"{_options.MaximumSourceFileSizeBytes / (1024 * 1024)} MB source limit.");
    }

    private void ValidateCodec(SKCodec codec)
    {
        if (codec.EncodedFormat is not (
                SKEncodedImageFormat.Jpeg
                or SKEncodedImageFormat.Png
                or SKEncodedImageFormat.Webp))
        {
            throw new ConsumablePhotoProcessingException(
                ConsumablePhotoProcessingError.UnsupportedFormat,
                "Only JPEG, PNG, and WebP photos are supported.");
        }

        if (codec.FrameCount > 1)
        {
            throw new ConsumablePhotoProcessingException(
                ConsumablePhotoProcessingError.AnimatedImage,
                "Animated images are not supported. Select a single-frame photo.");
        }

        var width = codec.Info.Width;
        var height = codec.Info.Height;
        if (width <= 0 || height <= 0)
        {
            throw new ConsumablePhotoProcessingException(
                ConsumablePhotoProcessingError.InvalidImage,
                "The selected image has invalid dimensions.");
        }

        var pixelCount = (long)width * height;
        if (pixelCount > _options.MaximumSourcePixelCount)
        {
            throw new ConsumablePhotoProcessingException(
                ConsumablePhotoProcessingError.PixelCountTooLarge,
                $"The selected image exceeds the configured "
                + $"{_options.MaximumSourcePixelCount:N0}-pixel limit.");
        }
    }

    private static SKBitmap Decode(SKCodec codec)
    {
        var alphaType = codec.Info.AlphaType == SKAlphaType.Opaque
            ? SKAlphaType.Opaque
            : SKAlphaType.Premul;
        var info = new SKImageInfo(
            codec.Info.Width,
            codec.Info.Height,
            SKColorType.Bgra8888,
            alphaType);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());
        if (result != SKCodecResult.Success)
        {
            bitmap.Dispose();
            throw new ConsumablePhotoProcessingException(
                ConsumablePhotoProcessingError.DecodeFailed,
                "The selected image is corrupted or could not be decoded.");
        }

        return bitmap;
    }

    private static SKBitmap ApplyOrientation(
        SKBitmap source,
        SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft)
        {
            return source.Copy();
        }

        var swapsDimensions = origin is
            SKEncodedOrigin.LeftTop
            or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom
            or SKEncodedOrigin.LeftBottom;
        var width = swapsDimensions ? source.Height : source.Width;
        var height = swapsDimensions ? source.Width : source.Height;
        var destination = new SKBitmap(
            new SKImageInfo(
                width,
                height,
                source.ColorType,
                source.AlphaType));

        using var canvas = new SKCanvas(destination);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(CreateOrientationMatrix(
            origin,
            source.Width,
            source.Height));
        canvas.DrawBitmap(source, 0, 0, ResizeSampling);
        canvas.Flush();
        return destination;
    }

    private static SKMatrix CreateOrientationMatrix(
        SKEncodedOrigin origin,
        int width,
        int height)
    {
        return origin switch
        {
            SKEncodedOrigin.TopRight =>
                new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight =>
                new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.BottomLeft =>
                new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.LeftTop =>
                new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop =>
                new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom =>
                new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1),
            SKEncodedOrigin.LeftBottom =>
                new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),
            _ => SKMatrix.Identity
        };
    }

    private static SKBitmap ResizeToFit(SKBitmap source, int maximumDimension)
    {
        var longestEdge = Math.Max(source.Width, source.Height);
        if (longestEdge <= maximumDimension)
        {
            return source.Copy();
        }

        var scale = maximumDimension / (double)longestEdge;
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        var resized = source.Resize(
            new SKImageInfo(
                width,
                height,
                source.ColorType,
                source.AlphaType),
            ResizeSampling);
        return resized
            ?? throw new ConsumablePhotoProcessingException(
                ConsumablePhotoProcessingError.ResizeFailed,
                "The selected photo could not be resized.");
    }

    private EncodingResult EncodeMain(
        SKBitmap bitmap,
        bool preserveTransparency)
    {
        if (preserveTransparency)
        {
            var png = Encode(bitmap, SKEncodedImageFormat.Png, quality: 100);
            if (png.Length <= _options.MaximumStoredImageSizeBytes)
            {
                return new EncodingResult(
                    png,
                    SKEncodedImageFormat.Png,
                    Quality: 100);
            }

            return EncodeLossyWithinLimit(
                bitmap,
                SKEncodedImageFormat.Webp,
                MainLossyQualities,
                _options.MaximumStoredImageSizeBytes,
                ConsumablePhotoProcessingError.StoredImageTooLarge,
                "The processed photo remains larger than the configured stored-image limit.");
        }

        return EncodeLossyWithinLimit(
            bitmap,
            SKEncodedImageFormat.Jpeg,
            MainLossyQualities,
            _options.MaximumStoredImageSizeBytes,
            ConsumablePhotoProcessingError.StoredImageTooLarge,
            "The processed photo remains larger than the configured stored-image limit.");
    }

    private EncodingResult? EncodeThumbnail(
        SKBitmap bitmap,
        SKEncodedImageFormat format,
        int mainQuality)
    {
        if (format == SKEncodedImageFormat.Png)
        {
            var content = Encode(bitmap, format, quality: 100);
            return content.Length <= _options.MaximumThumbnailSizeBytes
                ? new EncodingResult(content, format, Quality: 100)
                : null;
        }

        var qualities = ThumbnailLossyQualities
            .Where(quality => quality <= Math.Min(mainQuality, ThumbnailLossyQuality))
            .ToArray();
        foreach (var quality in qualities)
        {
            var content = Encode(bitmap, format, quality);
            if (content.Length <= _options.MaximumThumbnailSizeBytes)
            {
                return new EncodingResult(content, format, quality);
            }
        }

        return null;
    }

    private static EncodingResult EncodeLossyWithinLimit(
        SKBitmap bitmap,
        SKEncodedImageFormat format,
        IEnumerable<int> qualities,
        int maximumBytes,
        ConsumablePhotoProcessingError error,
        string message)
    {
        foreach (var quality in qualities)
        {
            var content = Encode(bitmap, format, quality);
            if (content.Length <= maximumBytes)
            {
                return new EncodingResult(content, format, quality);
            }
        }

        throw new ConsumablePhotoProcessingException(error, message);
    }

    private static byte[] Encode(
        SKBitmap bitmap,
        SKEncodedImageFormat format,
        int quality)
    {
        using var data = bitmap.Encode(format, quality);
        if (data is null)
        {
            throw new ConsumablePhotoProcessingException(
                ConsumablePhotoProcessingError.ResizeFailed,
                "The processed photo could not be encoded.");
        }

        return data.ToArray();
    }

    private static string ToContentType(SKEncodedImageFormat format)
    {
        return format switch
        {
            SKEncodedImageFormat.Jpeg => "image/jpeg",
            SKEncodedImageFormat.Png => "image/png",
            SKEncodedImageFormat.Webp => "image/webp",
            _ => throw new InvalidOperationException(
                "Unexpected processed image format.")
        };
    }

    private sealed record EncodingResult(
        byte[] Content,
        SKEncodedImageFormat Format,
        int Quality);
}
