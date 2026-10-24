using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ModelKitManager.Application.ConsumablePhotos;
using ModelKitManager.Application.Workshop;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Desktop.Views;
using SkiaSharp;

namespace ModelKitManager.Tests;

public sealed partial class EditorLifecycleTests
{
    [Fact]
    public async Task PhotoReadFailure_LeavesDetailsAndRelationshipsAvailable_AndRetryRecovers()
    {
        var bitmaps = new TrackingPhotoBitmaps();
        using var fixture = new Fixture(photoBitmaps: bitmaps);
        var photos = fixture.Services.GetRequiredService<IConsumablePhotoService>();
        fixture.PhotoReads.Overrides[nameof(IConsumablePhotoService.GetAsync)] = (_, _) =>
            Task.FromException<ConsumablePhotoDto?>(new IOException("Stored image read failed"));
        var list = fixture.Services.GetRequiredService<ConsumablesListViewModel>();
        await list.OpenConsumableDetailsAsync(1);
        var details = Assert.IsType<ConsumableDetailsSummaryViewModel>(list.SelectedConsumableDetails);
        Assert.Equal("Consumable", details.Name);
        Assert.Single(list.RelatedTools);
        Assert.True(details.CanRetryPhoto);
        Assert.False(list.IsBusy);
        Assert.Empty(fixture.Dialogs.Errors);

        fixture.PhotoReads.Overrides.Clear();
        await photos.SetAsync(1, Fixture.Photo());
        await list.RetrySelectedPhotoCommand.ExecuteAsync(null);
        Assert.Same(details, list.SelectedConsumableDetails);
        Assert.True(details.HasPhoto);
        Assert.False(details.CanRetryPhoto);
        Assert.Single(list.RelatedTools);

        await list.OpenConsumableDetailsAsync(1);
        Assert.Equal(1, bitmaps.Images[0].DisposeCount);
        list.Dispose();
        Assert.All(bitmaps.Images, image => Assert.Equal(1, image.DisposeCount));
    }

    [Fact]
    public async Task PhotoLoading_DoesNotDelayOpeningDetails_AndObsoleteFailureCannotReplaceNewSelection()
    {
        using var fixture = new Fixture();
        _ = fixture.Services.GetRequiredService<IConsumablePhotoService>();
        var pending = new TaskCompletionSource<ConsumablePhotoDto?>();
        fixture.PhotoReads.Overrides[nameof(IConsumablePhotoService.GetAsync)] = (_, _) => pending.Task;
        var list = fixture.Services.GetRequiredService<ConsumablesListViewModel>();
        await list.OpenConsumableDetailsAsync(1);
        var details = list.SelectedConsumableDetails!;
        Assert.True(list.IsDetailsOpen);
        Assert.False(list.IsBusy);
        Assert.True(details.IsLoadingPhoto);
        Assert.Single(list.RelatedTools);

        fixture.PhotoReads.Overrides.Clear();
        var nextDetails = await ((IWorkshopService)fixture.Workshop.Target).GetConsumableDetailsAsync(1);
        var refreshGate = new TaskCompletionSource<ConsumableDetailsDto?>();
        fixture.Workshop.Overrides[nameof(IWorkshopService.GetConsumableDetailsAsync)] = (_, _) => refreshGate.Task;
        var refresh = list.OpenConsumableDetailsAsync(1);
        pending.SetException(new IOException("Obsolete read failure"));
        Assert.Same(details, list.SelectedConsumableDetails);
        Assert.False(details.CanRetryPhoto);
        refreshGate.SetResult(nextDetails);
        await refresh;
        Assert.NotSame(details, list.SelectedConsumableDetails);
        Assert.False(list.SelectedConsumableDetails!.CanRetryPhoto);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Fact]
    public async Task UnreadableStoredPhoto_CanBeRetriedInEditor_AndOtherFieldsSaveWithoutChangingPhoto()
    {
        var bitmaps = new TrackingPhotoBitmaps { Fails = true };
        using var fixture = new Fixture(photoBitmaps: bitmaps);
        var photos = fixture.Services.GetRequiredService<IConsumablePhotoService>();
        await photos.SetAsync(1, Fixture.Photo());
        var editor = fixture.Services.GetRequiredService<ConsumableEditViewModel>();
        Assert.True(await editor.LoadForEditAsync(1));
        Assert.True(editor.CanRetryStoredPhoto);
        Assert.False(editor.IsDirty);
        editor.Name = "Other fields remain editable";
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.True(editor.CanRetryStoredPhoto);
        Assert.Equal(Fixture.Photo().Content, (await photos.GetAsync(1))!.Content);
        bitmaps.Fails = false;
        await editor.RetryStoredPhotoCommand.ExecuteAsync(null);
        Assert.True(editor.HasPhotoPreview);
        Assert.False(editor.CanRetryStoredPhoto);
        Assert.False(editor.IsDirty);
        editor.EndSession();
        Assert.All(bitmaps.Images, image => Assert.Equal(1, image.DisposeCount));
    }

    [Fact]
    public async Task StoredPhotoReadFailure_DoesNotBlockEditorOrAnUnrelatedSave()
    {
        using var fixture = new Fixture();
        var photos = fixture.Services.GetRequiredService<IConsumablePhotoService>();
        await photos.SetAsync(1, Fixture.Photo());
        fixture.PhotoReads.Overrides[nameof(IConsumablePhotoService.GetAsync)] = (_, _) =>
            Task.FromException<ConsumablePhotoDto?>(new IOException("Read failed"));
        var editor = fixture.Services.GetRequiredService<ConsumableEditViewModel>();
        Assert.True(await editor.LoadForEditAsync(1));
        editor.Name = "Saved despite photo read failure";
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.False(editor.IsDirty);
        Assert.True(editor.CanRetryStoredPhoto);
        fixture.PhotoReads.Overrides.Clear();
        Assert.Equal(Fixture.Photo().Content, (await photos.GetAsync(1))!.Content);
        Assert.Empty(fixture.Dialogs.Errors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelPhotoProcessing_RejectsLateResult_AndPreservesPreviousPendingChoice(bool pendingRemoval)
    {
        var bitmaps = new TrackingPhotoBitmaps();
        using var fixture = new Fixture(photoBitmaps: bitmaps);
        var photos = fixture.Services.GetRequiredService<IConsumablePhotoService>();
        await photos.SetAsync(1, Fixture.Photo());
        var editor = fixture.Services.GetRequiredService<ConsumableEditViewModel>();
        Assert.True(await editor.LoadForEditAsync(1));
        if (pendingRemoval) editor.RemovePhotoCommand.Execute(null);
        else await editor.SelectPhotoCommand.ExecuteAsync(null);
        var previous = editor.PhotoPreview;
        var previousState = editor.PhotoChangeStatusText;
        var entered = new TaskCompletionSource();
        var result = new TaskCompletionSource<ProcessedConsumablePhoto>();
        CancellationToken processingToken = default;
        fixture.Photos.Process = (_, token) =>
        {
            processingToken = token;
            entered.SetResult();
            return result.Task; // Deliberately ignore cancellation.
        };
        var processing = editor.SelectPhotoCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(editor.IsProcessingPhoto);
        editor.CancelPhotoProcessingCommand.Execute(null);
        Assert.True(editor.IsPhotoCancellationRequested);
        Assert.True(processingToken.IsCancellationRequested);
        result.SetResult(Fixture.Photo());
        await processing;
        Assert.False(editor.IsProcessingPhoto);
        Assert.False(editor.IsBusy);
        Assert.Same(previous, editor.PhotoPreview);
        Assert.Equal(previousState, editor.PhotoChangeStatusText);
        Assert.Contains("canceled", editor.PhotoValidationMessage);
        Assert.True(editor.IsDirty);
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal(pendingRemoval, await photos.GetAsync(1) is null);
        Assert.Equal("", editor.PhotoChangeStatusText);
        editor.EndSession();
        Assert.All(bitmaps.Images, image => Assert.Equal(1, image.DisposeCount));
    }

    [Fact]
    public async Task FailedPhotoReplacement_KeepsPendingImage_AndDisposesItOnlyWhenDiscarded()
    {
        var bitmaps = new TrackingPhotoBitmaps();
        using var fixture = new Fixture(photoBitmaps: bitmaps);
        var editor = fixture.Services.GetRequiredService<ConsumableEditViewModel>();
        Assert.True(await editor.LoadForEditAsync(1));
        await editor.SelectPhotoCommand.ExecuteAsync(null);
        var previous = editor.PhotoPreview;
        fixture.Photos.Process = (_, _) => Task.FromException<ProcessedConsumablePhoto>(
            new ConsumablePhotoProcessingException(ConsumablePhotoProcessingError.InvalidImage, "Invalid replacement."));
        await editor.SelectPhotoCommand.ExecuteAsync(null);
        Assert.Same(previous, editor.PhotoPreview);
        Assert.Equal(0, Assert.Single(bitmaps.Images).DisposeCount);
        Assert.Contains("Pending photo replacement", editor.PhotoChangeStatusText);
        Assert.Contains("previous photo choice is unchanged", editor.PhotoValidationMessage);
        fixture.Photos.Process = (_, _) => Task.FromResult(Fixture.Photo());
        bitmaps.Fails = true;
        await editor.SelectPhotoCommand.ExecuteAsync(null);
        Assert.Same(previous, editor.PhotoPreview);
        Assert.Contains("could not be previewed", editor.PhotoValidationMessage);
        Assert.Equal(0, Assert.Single(bitmaps.Images).DisposeCount);
        editor.EndSession();
        Assert.Equal(1, Assert.Single(bitmaps.Images).DisposeCount);
    }

    // Called by the existing STA layout verification, sharing its one Avalonia platform.
    private static void VerifyPhotoPreviewWindows()
    {
        var bitmaps = new TrackingPhotoBitmaps();
        for (var iteration = 0; iteration < 12; iteration++)
        {
            using var cancellation = new CancellationTokenSource();
            var cancel = iteration % 3 == 2;
            var service = new ConsumablePhotoPreviewService(bitmaps, window =>
            {
                window.Opacity = 0;
                window.ShowInTaskbar = false;
                var closed = new TaskCompletionSource();
                var image = bitmaps.Images[^1];
                var owner = iteration % 2 == 0
                    ? new Window { Opacity = 0, ShowInTaskbar = false } : null;
                window.Closed += (_, _) =>
                {
                    Assert.Equal(0, image.DisposeCount);
                    Assert.Null(window.FindControl<Image>("PhotoImage")!.Source);
                    owner?.Close();
                    closed.SetResult();
                };
                if (owner is null) window.Show();
                else
                {
                    owner.Show();
                    _ = window.ShowDialog(owner);
                }
                var viewport = window.FindControl<Border>("Viewport")!;
                var vm = Assert.IsType<ConsumablePhotoPreviewViewModel>(window.DataContext);
                Assert.True(viewport.Focusable);
                var buttons = window.GetVisualDescendants().OfType<Button>().ToArray();
                Assert.Equal(9, buttons.Length);
                Assert.All(buttons, button => Assert.True(button.Focusable));
                viewport.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.D0 });
                Assert.Equal(1920 / window.RenderScaling, vm.ImageWidth);
                viewport.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.OemPlus });
                Assert.Equal(2400 / window.RenderScaling, vm.ImageWidth);
                var left = vm.ImageLeft;
                viewport.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Right });
                Assert.True(vm.ImageLeft < left);
                viewport.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F });
                Assert.True(vm.ImageWidth <= viewport.Bounds.Width);
                if (cancel) cancellation.Cancel();
                else if (iteration % 3 == 0)
                    viewport.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                else buttons.Single(button => Equals(button.Content, "Close"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return closed.Task;
            });
            if (cancel) Assert.ThrowsAny<OperationCanceledException>(() => service.ShowAsync("Test photo", [1], cancellation.Token).GetAwaiter().GetResult());
            else Assert.True(service.ShowAsync("Test photo", [1]).GetAwaiter().GetResult());
            Assert.Equal(1, bitmaps.Images[^1].DisposeCount);
        }

        // Render a large translucent PNG through the real Desktop decoder without touching a catalog.
        using var source = new SKBitmap(new SKImageInfo(1920, 1080, SKColorType.Bgra8888, SKAlphaType.Premul));
        source.Erase(new SKColor(40, 120, 200, 120));
        using (var canvas = new SKCanvas(source))
        using (var paint = new SKPaint { Color = SKColors.OrangeRed }) canvas.DrawCircle(960, 540, 200, paint);
        using var encoded = source.Encode(SKEncodedImageFormat.Png, 100);
        var decoder = new ConsumablePhotoBitmapService(NullLogger<ConsumablePhotoBitmapService>.Instance);
        Assert.True(decoder.TryCreate(encoded.ToArray(), out var decoded));
        using var bitmap = (Bitmap)decoded!;
        var preview = new ConsumablePhotoPreviewWindow("Transparent photo", bitmap) { Opacity = 0, ShowInTaskbar = false };
        try
        {
            preview.Show();
            preview.Measure(new Size(900, 700));
            preview.Arrange(new Rect(0, 0, 900, 700));
            using var render = new RenderTargetBitmap(new PixelSize(900, 700), new Vector(96, 96));
            render.Render((Visual)preview.Content!);
            render.Save(Path.Combine(AppContext.BaseDirectory, "photo-preview.png"), PngBitmapEncoderOptions.Default);
        }
        finally { preview.Close(); }
    }

    private sealed class TrackingPhotoBitmaps : IConsumablePhotoBitmapService
    {
        public List<TrackingPhotoImage> Images { get; } = [];
        public bool Fails { get; set; }
        public bool TryCreate(byte[] content, out IImage? image)
        {
            image = null;
            if (Fails) return false;
            var created = new TrackingPhotoImage();
            Images.Add(created);
            image = created;
            return true;
        }
    }

    private sealed class TrackingPhotoImage : IImage, IDisposable
    {
        public Size Size => new(1920, 1080);
        public int DisposeCount { get; private set; }
        public void Draw(DrawingContext context, Rect sourceRect, Rect destRect) { }
        public void Dispose() => DisposeCount++;
    }
}
