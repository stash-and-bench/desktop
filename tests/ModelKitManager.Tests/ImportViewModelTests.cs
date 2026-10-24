using System.Text;
using ModelKitManager.Application.Import;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Desktop.ViewModels;
using ModelKitManager.Domain.Enums;
using static ModelKitManager.Tests.ScalematesImportTests;

namespace ModelKitManager.Tests;

public sealed class ImportViewModelTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnexpectedImportFailure_UsesStableDialog_AndPassesExceptionForLogging(bool throws)
    {
        var failure = new IOException("PRIVATE_MEMO_PHOTO_CSV_CONTENT");
        var services = new Services
        {
            // A failure need not have a row error; the dialog must not depend on Last().
            Result = new(0, 0, 0, []) { Outcome = ScalematesImportOutcome.Failed, Failure = failure }
        };
        if (throws) services.Import = (_, _) => throw failure;
        var viewModel = services.Create();
        await viewModel.SelectFileCommand.ExecuteAsync(null);
        await viewModel.ImportCommand.ExecuteAsync(null);
        Assert.Same(failure, services.ErrorException);
        Assert.DoesNotContain(failure.Message, services.ErrorMessages.Single());
        Assert.Contains(throws ? "could not be completed" : "Processing stopped", services.ErrorMessages.Single());
        Assert.False(viewModel.IsBusy);
        Assert.False(viewModel.ImportCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(ScalematesImportOutcome.Completed, 2, 0)]
    [InlineData(ScalematesImportOutcome.Failed, 2, 0)]
    [InlineData(ScalematesImportOutcome.Canceled, 2, 0)]
    [InlineData(ScalematesImportOutcome.Failed, 0, 1)]
    [InlineData(ScalematesImportOutcome.Failed, 0, 0)]
    public async Task AnyCommittedChanges_RefreshScreens_AndPreserveResultsInExport(
        ScalematesImportOutcome outcome, int imported, int lookups)
    {
        var services = new Services();
        services.Result = new(4, imported, 1,
            [new(3, "Bad price"), new(5, "Stopped", ScalematesImportErrorKind.Storage)])
        { Outcome = outcome, CreatedLookupRows = lookups, Failure = outcome == ScalematesImportOutcome.Failed ? new IOException("technical detail") : null };
        var viewModel = services.Create();
        var refreshed = 0;
        viewModel.ImportCompleted += (_, _) => refreshed++;
        await viewModel.SelectFileCommand.ExecuteAsync(null);
        Assert.Contains("2 valid row(s) ready", viewModel.ValidationSummary);
        Assert.True(viewModel.ImportCommand.CanExecute(null));
        Assert.Equal(0, services.ImportCalls);
        await viewModel.ImportCommand.ExecuteAsync(null);

        Assert.Equal(imported > 0 || lookups > 0 ? 1 : 0, refreshed);
        Assert.Equal(imported, viewModel.ImportedRows);
        Assert.Equal(4, viewModel.TotalRows);
        Assert.Equal(1, viewModel.InvalidRows);
        Assert.Equal(2, viewModel.Errors.Count);
        Assert.Contains($"{imported} kit(s) committed", viewModel.ResultSummary);
        Assert.DoesNotContain("technical detail", viewModel.ResultSummary);
        Assert.False(viewModel.ImportCommand.CanExecute(null));
        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.ExportErrorsCommand.CanExecute(null));
        await viewModel.ExportErrorsCommand.ExecuteAsync(null);
        var csv = Encoding.UTF8.GetString(services.Report!);
        Assert.Contains("Bad price", csv);
        Assert.Contains(outcome.ToString(), csv);
        Assert.Contains("error-report.csv", viewModel.ReportLocation);
        Assert.Equal(imported, viewModel.ImportedRows);
        Assert.Equal(2, viewModel.Errors.Count);
    }

    [Fact]
    public async Task Cancel_PassesToken_RetainsPartialResult_AndIgnoresLateProgress()
    {
        var services = new Services();
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IProgress<ScalematesImportProgress>? progress = null;
        services.Import = async (token, reports) =>
        {
            progress = reports;
            started.SetResult(token);
            await finish.Task;
            return new(2, 1, 0, [new(3, "Canceled", ScalematesImportErrorKind.Cancellation)])
            { Outcome = ScalematesImportOutcome.Canceled };
        };
        var viewModel = services.Create();
        await viewModel.SelectFileCommand.ExecuteAsync(null);
        var context = new QueuedContext();
        var previous = SynchronizationContext.Current;
        Task task;
        try
        {
            SynchronizationContext.SetSynchronizationContext(context);
            task = viewModel.ImportCommand.ExecuteAsync(null);
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); }
        var token = await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        progress!.Report(new(2, 1, 0, 0));
        context.Drain();
        Assert.Contains("2 row(s) read; 1 committed", viewModel.ProgressText);
        Assert.True(viewModel.CancelCommand.CanExecute(null));
        Assert.False(viewModel.SelectFileCommand.CanExecute(null));
        Assert.False(viewModel.CanEditOptions);
        viewModel.CancelCommand.Execute(null);
        Assert.True(token.IsCancellationRequested);
        Assert.True(viewModel.IsCanceling);
        Assert.False(viewModel.CancelCommand.CanExecute(null));
        finish.SetResult();
        await task;
        Assert.Equal(1, viewModel.ImportedRows);
        Assert.Contains("canceled", viewModel.StatusText);
        Assert.False(viewModel.IsBusy);

        // Deliver a queued callback from the completed operation deterministically.
        progress.Report(new(999, 999, 999, 999));
        context.Drain();
        Assert.Equal(1, viewModel.ImportedRows);
        Assert.Contains("canceled", viewModel.StatusText);
        Assert.Empty(viewModel.ProgressText);
    }

    [Fact]
    public async Task OptionsInvalidateValidation_AndImportUsesTheReviewedOptions()
    {
        var services = new Services();
        var viewModel = services.Create();
        await viewModel.SelectFileCommand.ExecuteAsync(null);
        viewModel.IncludeRowsWithoutLinks = true;
        Assert.False(viewModel.ImportCommand.CanExecute(null));
        await viewModel.ValidateCommand.ExecuteAsync(null);
        Assert.True(viewModel.ImportCommand.CanExecute(null));
        await viewModel.ImportCommand.ExecuteAsync(null);
        Assert.True(services.Options!.IncludeRowsWithoutLinks);
        Assert.Contains("committed separately", viewModel.CommitPolicy);
        Assert.Contains("retries", viewModel.CommitPolicy, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RealMalformedFile_ShowsPartialValidation_ThenPartialImportAndRefresh()
    {
        using var fixture = new Fixture();
        var services = new Services
        {
            File = Csv(Row("First copy"), Row("Second copy")) + "too,few,columns\n"
        };
        var viewModel = services.Create(fixture.Importer);
        var changes = 0;
        viewModel.ImportCompleted += (_, _) => changes++;
        await viewModel.SelectFileCommand.ExecuteAsync(null);
        Assert.Contains("did not reach the end", viewModel.ValidationSummary);
        Assert.Contains("2 valid row(s) ready", viewModel.ValidationSummary);
        Assert.True(viewModel.ImportCommand.CanExecute(null));
        Assert.Empty(await fixture.Store.ListAsync());
        await viewModel.ImportCommand.ExecuteAsync(null);
        Assert.Equal(2, viewModel.ImportedRows);
        Assert.Equal(1, changes);
        Assert.Contains("stopped", viewModel.StatusText);
        Assert.Single(viewModel.Errors);
        Assert.Equal(2, (await fixture.Store.ListAsync()).Count);
    }

    private sealed class Services : IScalematesCsvImporter, IImportFileOpenService, IExportFileSaveService, IUserDialogService
    {
        public string File { get; init; } = Csv(Row("Kit"));
        public ScalematesImportResult Result { get; set; } = new(1, 1, 0, []);
        public Func<CancellationToken, IProgress<ScalematesImportProgress>?, Task<ScalematesImportResult>>? Import { get; set; }
        public int ImportCalls { get; private set; }
        public ScalematesImportOptions? Options { get; private set; }
        public byte[]? Report { get; private set; }
        public Exception? ErrorException { get; private set; }
        public List<string> ErrorMessages { get; } = [];
        public ImportViewModel Create(IScalematesCsvImporter? importer = null) =>
            new(importer ?? this, this, new MutableKitLookupService(), this, this);
        public async Task<ScalematesImportResult> ImportAsync(Stream csvStream, KitStatus status,
            CancellationToken cancellationToken = default, IProgress<ScalematesImportProgress>? progress = null, ScalematesImportOptions? options = null)
        {
            ImportCalls++;
            Options = options;
            return Import is null ? Result : await Import(cancellationToken, progress);
        }
        public Task<ScalematesImportResult> ValidateAsync(Stream csvStream, CancellationToken cancellationToken = default,
            IProgress<ScalematesImportProgress>? progress = null, ScalematesImportOptions? options = null) =>
            Task.FromResult(new ScalematesImportResult(2, 0, 0, []) { ReadyRows = 2 });
        public Task<ImportFileSelection?> SelectScalematesCsvAsync(CancellationToken cancellationToken) =>
            Task.FromResult<ImportFileSelection?>(new("stash.csv", "test/stash.csv", Encoding.UTF8.GetBytes(File)));
        public Task<ExportFileSaveResult> SaveAsync(byte[] contents, string suggestedFileName, ExportFileKind fileKind,
            IProgress<ExportSaveProgress>? progress, CancellationToken cancellationToken)
        {
            Report = contents;
            return Task.FromResult(ExportFileSaveResult.Success("test/error-report.csv"));
        }
        public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText = "Cancel") => Task.FromResult(true);
        public Task ShowErrorAsync(string title, string message) => Task.CompletedTask;
        public Task ShowErrorAsync(string title, string message, Exception exception)
        {
            ErrorException = exception;
            ErrorMessages.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class QueuedContext : SynchronizationContext
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _queue = new();
        public override void Post(SendOrPostCallback callback, object? state)
        {
            if (state is ScalematesImportProgress) _queue.Enqueue(() => callback(state));
            else base.Post(callback, state);
        }
        public void Drain() { while (_queue.TryDequeue(out var callback)) callback(); }
    }
}
