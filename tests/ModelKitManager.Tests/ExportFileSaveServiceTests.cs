using System.Text;
using System.Reflection;
using Avalonia.Platform.Storage;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Tests;

public sealed class ExportFileSaveServiceTests
{
    private static readonly byte[] Original = Encoding.UTF8.GetBytes("Existing export — keep this intact\r\n");
    private static readonly byte[] Replacement = Encoding.UTF8.GetBytes("Модель,飛行機\r\n\"**Memo**\nsecond line\"\r\n");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LocalSave_CommitsOnlyAfterWritingFlushingAndClosing(bool existing)
    {
        using var environment = new ExportTestEnvironment();
        var path = Path.Combine(environment.RootPath, "Моделі 日本.csv");
        if (existing) await File.WriteAllBytesAsync(path, Original);
        var files = new ObservedFiles();
        files.BeforeCommit = (temporaryPath, destinationPath) =>
        {
            Assert.True(files.Flushed);
            Assert.Equal(path, destinationPath);
            Assert.Equal(Path.GetDirectoryName(path), Path.GetDirectoryName(temporaryPath));
            // Opening exclusively proves the staged stream has been closed before replacement.
            using var staged = new FileStream(temporaryPath, FileMode.Open, FileAccess.Read, FileShare.None);
            using var contents = new MemoryStream();
            staged.CopyTo(contents);
            Assert.Equal(Replacement, contents.ToArray());
            if (existing) Assert.Equal(Original, File.ReadAllBytes(path));
            else Assert.False(File.Exists(path));
        };
        var stages = new List<ExportSaveStage>();
        var result = await environment.CreateService(path, files).SaveAsync(
            Replacement, "snapshot.csv", ExportFileKind.Csv,
            new InlineProgress(value => stages.Add(value.Stage)), default);

        Assert.True(result.Saved);
        Assert.Equal(path, result.Location);
        Assert.Equal(Replacement, await File.ReadAllBytesAsync(path));
        Assert.Equal([ExportSaveStage.SelectingDestination, ExportSaveStage.Writing,
            ExportSaveStage.Writing, ExportSaveStage.Flushing, ExportSaveStage.Committing], stages);
        Assert.Equal([path], Directory.GetFiles(environment.RootPath));
    }

    [Theory]
    [InlineData(ExportSaveStage.Writing)]
    [InlineData(ExportSaveStage.Flushing)]
    [InlineData(ExportSaveStage.Committing)]
    public async Task CancellationBeforeCommit_PreservesExistingAndRemovesTemporaryFile(ExportSaveStage stage)
    {
        using var environment = new ExportTestEnvironment();
        var path = Path.Combine(environment.RootPath, "existing.xlsx");
        await File.WriteAllBytesAsync(path, Original);
        using var cancellation = new CancellationTokenSource();
        var progress = new InlineProgress(value =>
        {
            if (value.Stage == stage && (stage != ExportSaveStage.Writing || value.BytesWritten > 0))
                cancellation.Cancel();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => environment.CreateService(path).SaveAsync(
            new byte[200_000], "snapshot.xlsx", ExportFileKind.Excel, progress, cancellation.Token));

        Assert.Equal(Original, await File.ReadAllBytesAsync(path));
        Assert.Equal([path], Directory.GetFiles(environment.RootPath));
    }

    [Theory]
    [InlineData("write", true)]
    [InlineData("flush", true)]
    [InlineData("commit", true)]
    [InlineData("create", true)]
    [InlineData("write", false)]
    [InlineData("flush", false)]
    [InlineData("commit", false)]
    public async Task WriteDiskOrReplacementFailure_PreservesDestination(string failure, bool existing)
    {
        using var environment = new ExportTestEnvironment();
        var path = Path.Combine(environment.RootPath, "existing.csv");
        if (existing) await File.WriteAllBytesAsync(path, Original);
        var files = new FailingFiles(failure);

        var error = await Assert.ThrowsAsync<ExportFileSaveException>(() => environment.CreateService(path, files).SaveAsync(
            Replacement, "snapshot.csv", ExportFileKind.Csv, null, default));

        Assert.Equal(path, error.Location);
        Assert.IsAssignableFrom<IOException>(error.InnerException);
        if (existing) Assert.Equal(Original, await File.ReadAllBytesAsync(path));
        else Assert.False(File.Exists(path));
        Assert.Empty(Directory.GetFiles(environment.RootPath, "*.tmp"));
    }

    [Fact]
    public async Task LockedDestination_RejectsReplacementWithoutDamagingExistingExport()
    {
        if (!OperatingSystem.IsWindows()) return; // Windows sharing modes are the supported desktop contract.
        using var environment = new ExportTestEnvironment();
        var path = Path.Combine(environment.RootPath, "locked.xlsx");
        await File.WriteAllBytesAsync(path, Original);
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAsync<ExportFileSaveException>(() => environment.CreateService(path).SaveAsync(
                Replacement, "snapshot.xlsx", ExportFileKind.Excel, null, default));
        }
        Assert.Equal(Original, await File.ReadAllBytesAsync(path));
        Assert.Equal([path], Directory.GetFiles(environment.RootPath));
    }

    [Fact]
    public async Task CancellationAfterCommit_ReportsSaved()
    {
        using var environment = new ExportTestEnvironment();
        var path = Path.Combine(environment.RootPath, "saved.csv");
        await File.WriteAllBytesAsync(path, Original);
        using var cancellation = new CancellationTokenSource();
        var files = new ObservedFiles { AfterCommit = cancellation.Cancel };

        var result = await environment.CreateService(path, files).SaveAsync(
            Replacement, "snapshot.csv", ExportFileKind.Csv, null, cancellation.Token);

        Assert.True(cancellation.IsCancellationRequested);
        Assert.True(result.Saved);
        Assert.Equal(Replacement, await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task Fallback_ConcurrentIdenticalNamesNeverOverwriteAndReportActualPaths()
    {
        using var environment = new ExportTestEnvironment();
        var originalPath = Path.Combine(environment.RootPath, "snapshot.csv");
        await File.WriteAllBytesAsync(originalPath, Original);
        Directory.CreateDirectory(Path.Combine(environment.RootPath, "snapshot (1).csv"));
        var contents = Enumerable.Range(0, 6).Select(index => Encoding.UTF8.GetBytes($"Export {index}")).ToArray();

        var results = await Task.WhenAll(contents.Select(data => environment.CreateService().SaveAsync(
            data, "snapshot.csv", ExportFileKind.Csv, null, default)));

        Assert.Equal(results.Length, results.Select(result => result.Location).Distinct().Count());
        Assert.Equal(Original, await File.ReadAllBytesAsync(originalPath));
        for (var index = 0; index < results.Length; index++)
        {
            Assert.True(results[index].Saved);
            Assert.Equal(contents[index], await File.ReadAllBytesAsync(results[index].Location!));
        }
        Assert.Empty(Directory.GetFiles(environment.RootPath, "*.tmp"));
    }

    [Fact]
    public async Task ProviderWithoutAtomicReplacement_IsRejectedWithoutOpeningWriteStream()
    {
        using var environment = new ExportTestEnvironment();
        var file = new TestExportStorageFile(new Uri("content://provider/snapshot.xlsx"));
        var provider = new TestExportStorageProvider(file);
        var service = new ExportFileSaveService(() => provider.Provider, () => environment.RootPath);

        var result = await service.SaveAsync(Replacement, "snapshot.xlsx", ExportFileKind.Excel, null, default);

        Assert.Equal(ExportFileSaveOutcome.UnsupportedDestination, result.Outcome);
        Assert.False(result.Saved);
        Assert.Equal(file.Name, result.Location);
        Assert.Equal(0, file.WriteCalls);
        Assert.True(file.Disposed);
        Assert.Empty(Directory.GetFileSystemEntries(environment.RootPath));
    }

    [Fact]
    public async Task PickerCancellation_DoesNotCreateAnyFiles()
    {
        using var environment = new ExportTestEnvironment();
        var provider = new TestExportStorageProvider(null);
        var service = new ExportFileSaveService(() => provider.Provider, () => environment.RootPath);

        Assert.Equal(ExportFileSaveResult.Canceled,
            await service.SaveAsync(Replacement, "snapshot.csv", ExportFileKind.Csv, null, default));
        Assert.True(provider.Options!.ShowOverwritePrompt);
        Assert.Equal("csv", provider.Options.DefaultExtension);
        Assert.Empty(Directory.GetFileSystemEntries(environment.RootPath));
    }

    [Fact]
    public async Task CancellationWhilePickerOpen_DoesNotWriteReturnedFile()
    {
        using var environment = new ExportTestEnvironment();
        using var cancellation = new CancellationTokenSource();
        var path = Path.Combine(environment.RootPath, "existing.csv");
        await File.WriteAllBytesAsync(path, Original);
        var file = new TestExportStorageFile(new Uri(path));
        var selection = new TaskCompletionSource<IStorageFile?>();
        var provider = new TestExportStorageProvider(file) { Selection = selection.Task };
        var service = new ExportFileSaveService(() => provider.Provider, () => environment.RootPath);
        var save = service.SaveAsync(Replacement, "snapshot.csv", ExportFileKind.Csv, null, cancellation.Token);
        cancellation.Cancel();
        selection.SetResult(file.File);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => save);
        Assert.True(file.Disposed);
        Assert.Equal(0, file.WriteCalls);
        Assert.Equal(Original, await File.ReadAllBytesAsync(path));
        Assert.Equal([path], Directory.GetFiles(environment.RootPath));
    }

    [Fact]
    public async Task AlreadyCanceled_DoesNotShowPickerOrCreateFallbackDirectory()
    {
        using var environment = new ExportTestEnvironment();
        var service = new ExportFileSaveService(() => throw new Xunit.Sdk.XunitException("Picker accessed"),
            () => throw new Xunit.Sdk.XunitException("Fallback accessed"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.SaveAsync(
            Replacement, "snapshot.csv", ExportFileKind.Csv, null, new CancellationToken(true)));
        Assert.Empty(Directory.GetFileSystemEntries(environment.RootPath));
    }

    private sealed class InlineProgress : IProgress<ExportSaveProgress>
    {
        private readonly Action<ExportSaveProgress> _report;

        public InlineProgress(Action<ExportSaveProgress> report)
        {
            _report = report;
        }

        public void Report(ExportSaveProgress value) => _report(value);
    }

    private sealed class ObservedFiles : LocalExportFileOperations
    {
        public bool Flushed { get; private set; }
        public Action<string, string>? BeforeCommit { get; set; }
        public Action? AfterCommit { get; init; }
        public override void FlushToDisk(FileStream stream)
        {
            base.FlushToDisk(stream);
            Flushed = true;
        }
        public override void Commit(string temporaryPath, string destinationPath, bool overwrite)
        {
            BeforeCommit?.Invoke(temporaryPath, destinationPath);
            base.Commit(temporaryPath, destinationPath, overwrite);
            AfterCommit?.Invoke();
        }
    }

    internal sealed class FailingFiles : LocalExportFileOperations
    {
        private readonly string _failure;

        public FailingFiles(string failure)
        {
            _failure = failure;
        }

        public override FileStream CreateTemporaryFile(string path) => _failure switch
        {
            "create" => throw new IOException("Injected staging-file creation failure"),
            "write" => new PartialWriteFailureStream(path),
            _ => base.CreateTemporaryFile(path)
        };
        public override void FlushToDisk(FileStream stream)
        {
            if (_failure == "flush") throw new IOException("Injected disk-full failure during flush");
            base.FlushToDisk(stream);
        }
        public override void Commit(string temporaryPath, string destinationPath, bool overwrite)
        {
            if (_failure == "commit") throw new IOException("Injected replacement failure");
            base.Commit(temporaryPath, destinationPath, overwrite);
        }
    }

    private sealed class PartialWriteFailureStream
        : FileStream
    {
        public PartialWriteFailureStream(string path)
            : base(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous)
        {
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await base.WriteAsync(buffer[..Math.Min(4, buffer.Length)], cancellationToken);
            throw new IOException("Injected disk-full failure after a partial write");
        }
    }
}

internal sealed class ExportTestEnvironment : IDisposable
{
    public string RootPath { get; } = Path.Combine(Path.GetTempPath(), "ModelKitManager.Tests", Guid.NewGuid().ToString("N"));
    public ExportTestEnvironment() => Directory.CreateDirectory(RootPath);
    public ExportFileSaveService CreateService(string? path = null, LocalExportFileOperations? files = null) =>
        new(() => path is null ? null : new TestExportStorageProvider(new TestExportStorageFile(new Uri(path))).Provider, () => RootPath, files);
    public void Dispose() => Directory.Delete(RootPath, recursive: true);
}

internal sealed class TestExportStorageProvider
{
    public TestExportStorageProvider(TestExportStorageFile? file)
    {
        Provider = ExportStorageProxy.Create<IStorageProvider>((name, arguments) => name switch
        {
            "get_CanSave" => true,
            "SaveFilePickerAsync" => SelectAsync((FilePickerSaveOptions)arguments![0]!, file),
            _ => throw new Xunit.Sdk.XunitException($"Unexpected provider call: {name}")
        });
    }
    public IStorageProvider Provider { get; }
    public Task<IStorageFile?>? Selection { get; init; }
    public FilePickerSaveOptions? Options { get; private set; }
    private Task<IStorageFile?> SelectAsync(FilePickerSaveOptions options, TestExportStorageFile? file)
    {
        Options = options;
        return Selection ?? Task.FromResult(file?.File);
    }
}

internal sealed class TestExportStorageFile
{
    public TestExportStorageFile(Uri path)
    {
        File = ExportStorageProxy.Create<IStorageFile>((name, _) => name switch
        {
            "get_Path" => path,
            "get_Name" => Name,
            "Dispose" => DisposeFile(),
            "OpenWriteAsync" => OpenWriteAsync(),
            _ => throw new Xunit.Sdk.XunitException($"Unexpected storage-file call: {name}")
        });
    }
    public IStorageFile File { get; }
    public string Name => "snapshot";
    public bool Disposed { get; private set; }
    public int WriteCalls { get; private set; }
    private object? DisposeFile()
    {
        Disposed = true;
        return null;
    }
    private Task<Stream> OpenWriteAsync()
    {
        WriteCalls++;
        throw new Xunit.Sdk.XunitException("A provider write stream must never be opened");
    }
}

// Avalonia 12 marks storage interfaces as not client implementable. A runtime proxy lets tests
// observe the picker boundary without depending on Avalonia's platform implementations.
public class ExportStorageProxy : DispatchProxy
{
    private Func<string, object?[]?, object?> _invoke = null!;
    public static T Create<T>(Func<string, object?[]?, object?> invoke) where T : class
    {
        var proxy = Create<T, ExportStorageProxy>();
        ((ExportStorageProxy)(object)proxy)._invoke = invoke;
        return proxy;
    }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => _invoke(targetMethod!.Name, args);
}
