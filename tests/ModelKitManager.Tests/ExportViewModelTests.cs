using ModelKitManager.Application.Currencies;
using ModelKitManager.Application.Export;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;

namespace ModelKitManager.Tests;

public sealed class ExportViewModelTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Completion_ShowsActualPathSizeAndFormat(bool excel)
    {
        var services = new ExportServices();
        var viewModel = Create(services);
        await (excel ? viewModel.ExportExcelCommand : viewModel.ExportCsvCommand).ExecuteAsync(null);

        Assert.Equal(excel ? ExportFileKind.Excel : ExportFileKind.Csv, services.Kind);
        Assert.Equal(excel ? "model-kits-20261024-120000.xlsx" : "model-kits-20261024-120000.csv", services.SuggestedName);
        Assert.StartsWith(excel ? "Excel export saved" : "CSV export saved", viewModel.StatusText);
        Assert.Contains("2", viewModel.StatusText);
        Assert.Contains("KB", viewModel.StatusText);
        Assert.Equal("actual/snapshot (2).xlsx", viewModel.SavedLocation);
        Assert.True(viewModel.HasSavedLocation);
        Assert.Equal(100, viewModel.ProgressValue);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.ExportExcelCommand.CanExecute(null));
        Assert.True(viewModel.ExportCsvCommand.CanExecute(null));
        Assert.False(viewModel.CancelExportCommand.CanExecute(null));
        Assert.Empty(services.Errors);
    }

    [Fact]
    public async Task CancelDuringGeneration_PreventsSavingEvenWhenExporterIgnoresCancellation()
    {
        var services = new ExportServices();
        var generated = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        services.Generate = _ => generated.Task;
        var viewModel = Create(services);
        var export = viewModel.ExportExcelCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsBusy);
        Assert.False(viewModel.ExportExcelCommand.CanExecute(null));
        Assert.False(viewModel.ExportCsvCommand.CanExecute(null));
        Assert.True(viewModel.CancelExportCommand.CanExecute(null));
        viewModel.CancelExportCommand.Execute(null);
        Assert.True(viewModel.IsCanceling);
        Assert.False(viewModel.CancelExportCommand.CanExecute(null));
        generated.SetResult([1, 2, 3]);
        await export;

        Assert.Contains("canceled", viewModel.StatusText);
        Assert.Contains("unchanged", viewModel.StatusText);
        Assert.Equal(0, services.SaveCalls);
        Assert.False(viewModel.HasSavedLocation);
        Assert.False(viewModel.IsBusy);
        Assert.Empty(services.Errors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelDuringSave_ReportsCommitOutcome(bool committed)
    {
        var services = new ExportServices();
        var saving = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        services.Save = async (_, token) =>
        {
            saving.SetResult(token);
            await finish.Task;
            if (!committed) token.ThrowIfCancellationRequested();
            return ExportFileSaveResult.Success("actual/saved.csv");
        };
        var viewModel = Create(services);
        var export = viewModel.ExportCsvCommand.ExecuteAsync(null);
        var token = await saving.Task.WaitAsync(TimeSpan.FromSeconds(10));
        viewModel.CancelExportCommand.Execute(null);
        Assert.True(token.IsCancellationRequested);
        finish.SetResult();
        await export;

        Assert.Contains(committed ? "saved" : "canceled", viewModel.StatusText);
        Assert.Equal(committed, viewModel.HasSavedLocation);
        Assert.False(viewModel.IsBusy);
        Assert.Empty(services.Errors);
    }

    [Fact]
    public async Task UnsupportedStorage_IsNotReportedAsSavedOrCanceled()
    {
        var services = new ExportServices { Save = (_, _) => Task.FromResult(ExportFileSaveResult.Unsupported("provider/export.xlsx")) };
        var viewModel = Create(services);
        await viewModel.ExportExcelCommand.ExecuteAsync(null);

        Assert.Contains("not saved", viewModel.StatusText);
        Assert.DoesNotContain("canceled", viewModel.StatusText);
        Assert.False(viewModel.HasSavedLocation);
        var error = Assert.Single(services.Errors);
        Assert.Contains("provider/export.xlsx", error.Message);
        Assert.Contains("local folder", error.Message);
        Assert.Null(error.Exception);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Failure_OnlyClaimsUnchangedWhenSaveServiceGuaranteesIt(bool safeFailure)
    {
        var failure = safeFailure
            ? new ExportFileSaveException("actual/locked.xlsx", new IOException("Technical details"))
            : new Exception("Technical details");
        var services = new ExportServices { Save = (_, _) => Task.FromException<ExportFileSaveResult>(failure) };
        var viewModel = Create(services);
        await viewModel.ExportExcelCommand.ExecuteAsync(null);

        var error = Assert.Single(services.Errors);
        Assert.Same(failure, error.Exception);
        Assert.DoesNotContain("Technical details", error.Message);
        Assert.Equal(safeFailure, error.Message.Contains("unchanged", StringComparison.Ordinal));
        if (safeFailure)
        {
            Assert.Contains("actual/locked.xlsx", error.Message);
            Assert.Contains("disk space", error.Message);
        }
        Assert.False(viewModel.HasSavedLocation);
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.ExportCsvCommand.CanExecute(null));
    }

    [Fact]
    public async Task SavingProgress_ShowsBytesWrittenAndWaitsForCommitBeforeCompletion()
    {
        var services = new ExportServices();
        var saving = new TaskCompletionSource<IProgress<ExportSaveProgress>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource<ExportFileSaveResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        services.Save = (progress, _) =>
        {
            saving.SetResult(progress!);
            return finish.Task;
        };
        var viewModel = Create(services);
        var export = viewModel.ExportCsvCommand.ExecuteAsync(null);
        var progress = await saving.Task.WaitAsync(TimeSpan.FromSeconds(10));

        await ReportAndWaitAsync(new(ExportSaveStage.Writing, 1024, 2048), "Saving CSV export (50%)");
        Assert.Equal(50, viewModel.ProgressValue);
        Assert.False(viewModel.IsProgressIndeterminate);
        Assert.False(viewModel.HasSavedLocation);
        await ReportAndWaitAsync(new(ExportSaveStage.Flushing), "Finishing CSV export; waiting for disk writes");
        Assert.True(viewModel.IsProgressIndeterminate);
        await ReportAndWaitAsync(new(ExportSaveStage.Committing), "Finalizing CSV export");
        Assert.False(export.IsCompleted);
        Assert.True(viewModel.IsBusy);
        finish.SetResult(ExportFileSaveResult.Success("actual/saved.csv"));
        await export;
        Assert.Equal("actual/saved.csv", viewModel.SavedLocation);
        Assert.Contains("saved", viewModel.StatusText);

        async Task ReportAndWaitAsync(ExportSaveProgress value, string expectedStatus)
        {
            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(viewModel.StatusText) && viewModel.StatusText == expectedStatus)
                    changed.TrySetResult();
            }
            viewModel.PropertyChanged += OnChanged;
            try
            {
                progress.Report(value);
                await changed.Task.WaitAsync(TimeSpan.FromSeconds(10));
            }
            finally { viewModel.PropertyChanged -= OnChanged; }
        }
    }

    [Fact]
    public async Task PickerCanceledAfterSuccessfulExport_ClearsPreviousCompletionPath()
    {
        var services = new ExportServices();
        var viewModel = Create(services);
        await viewModel.ExportCsvCommand.ExecuteAsync(null);
        Assert.True(viewModel.HasSavedLocation);
        services.Save = (_, _) => Task.FromResult(ExportFileSaveResult.Canceled);
        await viewModel.ExportCsvCommand.ExecuteAsync(null);
        Assert.False(viewModel.HasSavedLocation);
        Assert.Contains("canceled", viewModel.StatusText);
        Assert.Empty(services.Errors);
    }

    private static ExportViewModel Create(ExportServices services) => new(services, services, services, services, new CurrencyOptions(), new TestTimeProvider(3));

    private sealed class ExportServices : IModelKitExcelExporter, IModelKitCsvExporter, IExportFileSaveService, IUserDialogService
    {
        public Func<CancellationToken, Task<byte[]>> Generate { get; set; } = _ => Task.FromResult(new byte[2048]);
        public Func<IProgress<ExportSaveProgress>?, CancellationToken, Task<ExportFileSaveResult>> Save { get; set; } =
            (_, _) => Task.FromResult(ExportFileSaveResult.Success("actual/snapshot (2).xlsx"));
        public List<(string Message, Exception? Exception)> Errors { get; } = [];
        public int SaveCalls { get; private set; }
        public ExportFileKind Kind { get; private set; }
        public string? SuggestedName { get; private set; }
        public Task<byte[]> ExportAsync(CancellationToken cancellationToken) => Generate(cancellationToken);
        public Task<ExportFileSaveResult> SaveAsync(byte[] contents, string suggestedFileName, ExportFileKind fileKind,
            IProgress<ExportSaveProgress>? progress, CancellationToken cancellationToken)
        {
            SaveCalls++;
            Kind = fileKind;
            SuggestedName = suggestedFileName;
            return Save(progress, cancellationToken);
        }
        public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel") => throw new NotSupportedException();
        public Task ShowErrorAsync(string title, string message)
        {
            Errors.Add((message, null));
            return Task.CompletedTask;
        }
        public Task ShowErrorAsync(string title, string message, Exception exception)
        {
            Errors.Add((message, exception));
            return Task.CompletedTask;
        }
    }
}
