using Avalonia;
using Avalonia.Media;
using Microsoft.Extensions.Logging.Abstractions;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Tests.Workshop;

public sealed class ConsumableThumbnailCacheTests
{
    [Fact]
    public async Task IdleExpirationStartsAtFinalReleaseAndRetainsLeasedImages()
    {
        var clock = new TestTimeProvider();
        var photos = new StubPhotoService();
        var bitmaps = new StubBitmapService();
        using var cache = new ConsumableThumbnailCache(photos, bitmaps,
            NullLogger<ConsumableThumbnailCache>.Instance, clock);
        var leased = Assert.IsType<StubImage>(await cache.AcquireAsync(1));
        clock.Advance(TimeSpan.FromMinutes(20));
        var same = await cache.AcquireAsync(1);
        Assert.Same(leased, same);
        Assert.False(leased.IsDisposed);
        cache.Release(1);
        cache.Release(1);

        clock.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromTicks(1));
        Assert.NotNull(await cache.AcquireAsync(2));
        cache.Release(2);
        Assert.False(leased.IsDisposed);
        clock.Advance(TimeSpan.FromTicks(1));
        Assert.NotNull(await cache.AcquireAsync(3));
        cache.Release(3);
        Assert.True(leased.IsDisposed);
        Assert.NotSame(leased, await cache.AcquireAsync(1));
        Assert.Equal(new[] { 1, 2, 3, 1 }, photos.ThumbnailRequests);
        Assert.Equal(0, photos.FullPhotoRequestCount);
    }

    [Fact]
    public async Task AcquireAsync_LoadsOnlyThumbnailAndReusesBoundedDecodedEntry()
    {
        var photos = new StubPhotoService();
        var bitmaps = new StubBitmapService();
        using var cache = new ConsumableThumbnailCache(
            photos,
            bitmaps,
            NullLogger<ConsumableThumbnailCache>.Instance, new TestTimeProvider());

        var first = await cache.AcquireAsync(1);
        cache.Release(1);
        var second = await cache.AcquireAsync(1);
        cache.Release(1);

        Assert.Same(first, second);
        Assert.Single(photos.ThumbnailRequests);
        Assert.All(photos.ThumbnailRequests, id => Assert.Equal(1, id));
        Assert.Equal(0, photos.FullPhotoRequestCount);
        Assert.Equal(1, bitmaps.DecodeCount);

        cache.Clear();
        Assert.True(Assert.IsType<StubImage>(first).IsDisposed);
    }

    [Fact]
    public async Task Cache_EvictsLeastRecentlyUsedUnleasedEntryAtCapacity()
    {
        var photos = new StubPhotoService();
        var bitmaps = new StubBitmapService();
        using var cache = new ConsumableThumbnailCache(
            photos,
            bitmaps,
            NullLogger<ConsumableThumbnailCache>.Instance, new TestTimeProvider());

        StubImage? first = null;
        for (var id = 1; id <= 33; id++)
        {
            var image = Assert.IsType<StubImage>(await cache.AcquireAsync(id));
            first ??= image;
            cache.Release(id);
        }

        Assert.True(first!.IsDisposed);
        Assert.Equal(33, bitmaps.DecodeCount);
    }

    [Fact]
    public async Task Cache_RemainsBoundedWhenEveryEntryIsLeased()
    {
        var photos = new StubPhotoService();
        var bitmaps = new StubBitmapService();
        using var cache = new ConsumableThumbnailCache(
            photos,
            bitmaps,
            NullLogger<ConsumableThumbnailCache>.Instance, new TestTimeProvider());

        for (var id = 1; id <= 32; id++)
        {
            Assert.NotNull(await cache.AcquireAsync(id));
        }

        Assert.Null(await cache.AcquireAsync(33));
        Assert.Equal(33, photos.ThumbnailRequests.Count);
        Assert.Equal(33, bitmaps.DecodeCount);
        Assert.True(bitmaps.Images[32].IsDisposed);
        Assert.All(
            bitmaps.Images.Take(32),
            image => Assert.False(image.IsDisposed));
    }

    [Fact]
    public async Task Clear_DiscardsThumbnailLoadedBeforeInvalidation()
    {
        var photos = new BlockingPhotoService();
        var bitmaps = new StubBitmapService();
        using var cache = new ConsumableThumbnailCache(
            photos,
            bitmaps,
            NullLogger<ConsumableThumbnailCache>.Instance, new TestTimeProvider());

        var acquire = cache.AcquireAsync(7);
        await photos.RequestStarted.Task;

        cache.Clear();
        photos.CompleteRequest();

        Assert.Null(await acquire);
        Assert.True(bitmaps.Images[0].IsDisposed);
        Assert.NotNull(await cache.AcquireAsync(7));
        Assert.Equal(2, photos.ThumbnailRequests.Count);
    }

    [Fact]
    public async Task InvalidThumbnailData_ReturnsPlaceholderResultWithoutThrowing()
    {
        var photos = new StubPhotoService();
        using var cache = new ConsumableThumbnailCache(
            photos,
            new StubBitmapService { Fail = true },
            NullLogger<ConsumableThumbnailCache>.Instance, new TestTimeProvider());

        Assert.Null(await cache.AcquireAsync(42));
        Assert.Equal(0, photos.FullPhotoRequestCount);
    }

    private sealed class StubPhotoService : IConsumablePhotoService
    {
        public List<int> ThumbnailRequests { get; } = [];

        public int FullPhotoRequestCount { get; private set; }

        public Task<ConsumablePhotoDto?> GetAsync(
            int consumableId,
            CancellationToken cancellationToken = default)
        {
            FullPhotoRequestCount++;
            return Task.FromResult<ConsumablePhotoDto?>(null);
        }

        public Task<ConsumablePhotoThumbnailDto?> GetThumbnailAsync(
            int consumableId,
            CancellationToken cancellationToken = default)
        {
            ThumbnailRequests.Add(consumableId);
            return Task.FromResult<ConsumablePhotoThumbnailDto?>(
                new ConsumablePhotoThumbnailDto
                {
                    ConsumableId = consumableId,
                    Content = [(byte)consumableId],
                    ContentType = "image/jpeg",
                    Width = 1,
                    Height = 1,
                    ContentLength = 1
                });
        }

        public Task SetAsync(
            int consumableId,
            ProcessedConsumablePhoto photo,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task RemoveAsync(
            int consumableId,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class StubBitmapService : IConsumablePhotoBitmapService
    {
        public int DecodeCount { get; private set; }

        public bool Fail { get; init; }

        public List<StubImage> Images { get; } = [];

        public bool TryCreate(byte[] content, out IImage? image)
        {
            if (Fail)
            {
                image = null;
                return false;
            }

            DecodeCount++;
            var created = new StubImage();
            Images.Add(created);
            image = created;
            return true;
        }
    }

    private sealed class BlockingPhotoService : IConsumablePhotoService
    {
        private readonly TaskCompletionSource _continueRequest =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _hasBlocked;

        public TaskCompletionSource RequestStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<int> ThumbnailRequests { get; } = [];

        public Task<ConsumablePhotoDto?> GetAsync(
            int consumableId,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Full photos must not be loaded.");

        public async Task<ConsumablePhotoThumbnailDto?> GetThumbnailAsync(
            int consumableId,
            CancellationToken cancellationToken = default)
        {
            ThumbnailRequests.Add(consumableId);
            if (!_hasBlocked)
            {
                _hasBlocked = true;
                RequestStarted.TrySetResult();
                await _continueRequest.Task.WaitAsync(cancellationToken);
            }

            return new ConsumablePhotoThumbnailDto
            {
                ConsumableId = consumableId,
                Content = [(byte)consumableId],
                ContentType = "image/jpeg",
                Width = 1,
                Height = 1,
                ContentLength = 1
            };
        }

        public Task SetAsync(
            int consumableId,
            ProcessedConsumablePhoto photo,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task RemoveAsync(
            int consumableId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public void CompleteRequest() => _continueRequest.TrySetResult();
    }

    private sealed class StubImage : IImage, IDisposable
    {
        public Size Size => new(1, 1);

        public bool IsDisposed { get; private set; }

        public void Draw(
            DrawingContext context,
            Rect sourceRect,
            Rect destRect)
        {
        }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }
}
