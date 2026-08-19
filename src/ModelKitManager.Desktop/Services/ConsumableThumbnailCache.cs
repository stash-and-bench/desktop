using Avalonia.Media;
using Microsoft.Extensions.Logging;
using ModelKitManager.Application.ConsumablePhotos;

namespace ModelKitManager.Desktop.Services;

public sealed class ConsumableThumbnailCache
    : IConsumableThumbnailCache,
      IDisposable
{
    private const int MaximumEntries = 32;
    private static readonly TimeSpan MaximumIdleTime = TimeSpan.FromMinutes(10);

    private readonly object _sync = new();
    private readonly IConsumablePhotoService _photos;
    private readonly IConsumablePhotoBitmapService _bitmaps;
    private readonly ILogger<ConsumableThumbnailCache> _logger;
    private readonly Dictionary<int, CacheEntry> _entries = [];
    private int _generation;
    private bool _disposed;

    public ConsumableThumbnailCache(
        IConsumablePhotoService photos,
        IConsumablePhotoBitmapService bitmaps,
        ILogger<ConsumableThumbnailCache> logger)
    {
        _photos = photos;
        _bitmaps = bitmaps;
        _logger = logger;
    }

    public async Task<IImage?> AcquireAsync(
        int consumableId,
        CancellationToken cancellationToken = default)
    {
        int generation;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            TrimCore(DateTimeOffset.UtcNow);
            if (_entries.TryGetValue(consumableId, out var cached))
            {
                cached.LeaseCount++;
                cached.LastAccessedAt = DateTimeOffset.UtcNow;
                return cached.Image;
            }

            generation = _generation;
        }

        var thumbnail = await _photos.GetThumbnailAsync(
            consumableId,
            cancellationToken);
        if (thumbnail is null)
        {
            return null;
        }

        if (!_bitmaps.TryCreate(thumbnail.Content, out var bitmap)
            || bitmap is null)
        {
            _logger.LogWarning(
                "Could not display the thumbnail for consumable {ConsumableId}.",
                consumableId);
            return null;
        }

        lock (_sync)
        {
            if (_disposed)
            {
                DisposeImage(bitmap);
                throw new ObjectDisposedException(nameof(ConsumableThumbnailCache));
            }

            if (generation != _generation)
            {
                DisposeImage(bitmap);
                return null;
            }

            if (_entries.TryGetValue(consumableId, out var concurrent))
            {
                DisposeImage(bitmap);
                concurrent.LeaseCount++;
                concurrent.LastAccessedAt = DateTimeOffset.UtcNow;
                return concurrent.Image;
            }

            TrimCore(DateTimeOffset.UtcNow);
            if (_entries.Count >= MaximumEntries)
            {
                var candidate = _entries
                    .Where(pair => pair.Value.LeaseCount == 0)
                    .OrderBy(pair => pair.Value.LastAccessedAt)
                    .Select(pair => (int?)pair.Key)
                    .FirstOrDefault();
                if (candidate.HasValue)
                {
                    RemoveCore(candidate.Value);
                }
            }

            if (_entries.Count >= MaximumEntries)
            {
                DisposeImage(bitmap);
                return null;
            }

            _entries.Add(
                consumableId,
                new CacheEntry(bitmap)
                {
                    LeaseCount = 1,
                    LastAccessedAt = DateTimeOffset.UtcNow
                });
            TrimCore(DateTimeOffset.UtcNow);
            return bitmap;
        }
    }

    public void Release(int consumableId)
    {
        lock (_sync)
        {
            if (_disposed
                || !_entries.TryGetValue(consumableId, out var entry))
            {
                return;
            }

            entry.LeaseCount = Math.Max(0, entry.LeaseCount - 1);
            entry.LastAccessedAt = DateTimeOffset.UtcNow;
            TrimCore(entry.LastAccessedAt);
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _generation++;
            foreach (var entry in _entries.Values)
            {
                DisposeImage(entry.Image);
            }

            _entries.Clear();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _generation++;
            foreach (var entry in _entries.Values)
            {
                DisposeImage(entry.Image);
            }

            _entries.Clear();
        }
    }

    private void TrimCore(DateTimeOffset now)
    {
        var expired = _entries
            .Where(pair =>
                pair.Value.LeaseCount == 0
                && now - pair.Value.LastAccessedAt >= MaximumIdleTime)
            .Select(pair => pair.Key)
            .ToArray();
        foreach (var key in expired)
        {
            RemoveCore(key);
        }

        while (_entries.Count > MaximumEntries)
        {
            var candidate = _entries
                .Where(pair => pair.Value.LeaseCount == 0)
                .OrderBy(pair => pair.Value.LastAccessedAt)
                .Select(pair => (int?)pair.Key)
                .FirstOrDefault();
            if (!candidate.HasValue)
            {
                break;
            }

            RemoveCore(candidate.Value);
        }
    }

    private void RemoveCore(int consumableId)
    {
        if (_entries.Remove(consumableId, out var entry))
        {
            DisposeImage(entry.Image);
        }
    }

    private static void DisposeImage(IImage image)
    {
        (image as IDisposable)?.Dispose();
    }

    private sealed class CacheEntry
    {
        public CacheEntry(IImage image)
        {
            Image = image;
        }

        public IImage Image { get; }

        public int LeaseCount { get; set; }

        public DateTimeOffset LastAccessedAt { get; set; }
    }
}
