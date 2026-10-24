using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Import;
using ModelKitManager.Application.Lookups;
using ModelKitManager.Desktop.Services;
using ModelKitManager.Domain.Enums;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class ImportViewModel : PageViewModelBase
{
    private readonly IUserDialogService _dialogs;
    private readonly IImportFileOpenService _fileOpenService;
    private readonly IExportFileSaveService _fileSaveService;
    private readonly IScalematesCsvImporter _importer;
    private byte[]? _selectedFileContents;
    private ScalematesImportResult? _validation;
    private ScalematesImportResult? _lastReport;
    private bool _lastWasValidation;
    private object? _activeOperation;

    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private bool isCanceling;
    [ObservableProperty] private bool includeRowsWithoutLinks;
    [ObservableProperty] private string selectedFileName = "No file selected";
    [ObservableProperty] private string selectedFileLocation = "Choose a Scalemates My stash CSV export.";
    [ObservableProperty] private KitStatusLookupItemDto? selectedStatus;
    [ObservableProperty] private string statusText = "Ready to select a file";
    [ObservableProperty] private string validationSummary = "Select a file to validate it before importing.";
    [ObservableProperty] private string resultSummary = "No import has been run yet.";
    [ObservableProperty] private string progressText = string.Empty;
    [ObservableProperty] private string reportLocation = string.Empty;
    [ObservableProperty] private int totalRows;
    [ObservableProperty] private int importedRows;
    [ObservableProperty] private int skippedExistingRows;
    [ObservableProperty] private int skippedMissingLinkRows;
    [ObservableProperty] private int invalidRows;

    public ImportViewModel(
        IScalematesCsvImporter importer,
        IImportFileOpenService fileOpenService,
        IKitLookupService lookups,
        IUserDialogService dialogs,
        IExportFileSaveService fileSaveService)
        : base("Import", "Scalemates data import")
    {
        _importer = importer;
        _fileOpenService = fileOpenService;
        _fileSaveService = fileSaveService;
        _dialogs = dialogs;
        foreach (var status in lookups.ListKitStatuses()) Statuses.Add(status);
        SelectedStatus = Statuses.FirstOrDefault(status => status.Status == KitStatus.Backlog);
    }

    // Raised for any committed kit or lookup, including stopped/canceled imports.
    public event EventHandler? ImportCompleted;
    public ObservableCollection<KitStatusLookupItemDto> Statuses { get; } = new();
    public ObservableCollection<ScalematesImportRowError> Errors { get; } = new();
    public bool HasSelectedFile => _selectedFileContents is not null;
    public bool HasErrors => Errors.Count > 0;
    public bool CanEditOptions => !IsBusy;

    public string CommitPolicy =>
        "Each kit is committed separately. Invalid rows are skipped; malformed CSV, storage failure, or Cancel stops the import. "
        + "Committed kits are kept. Missing lookup values are saved separately and may remain even if their kit is not saved. "
        + "Retries compare the number of valid source copies per link with the catalog, preserving multiple owned copies. "
        + "Rows without links are skipped unless you explicitly include them; including them can add copies on every retry.";

    [RelayCommand(CanExecute = nameof(CanSelectFile))]
    private async Task SelectFileAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        StatusText = "Selecting Scalemates CSV file";
        try
        {
            var selectedFile = await _fileOpenService.SelectScalematesCsvAsync(cancellationToken);
            if (selectedFile is null)
            {
                StatusText = "File selection canceled";
                return;
            }
            _selectedFileContents = selectedFile.Contents;
            SelectedFileName = selectedFile.FileName;
            SelectedFileLocation = selectedFile.Location;
            _validation = null;
            _lastReport = null;
            ResetResults();
            OnPropertyChanged(nameof(HasSelectedFile));
            await ProcessAsync(true, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            StatusText = "File selection canceled";
        }
        catch (Exception ex)
        {
            StatusText = "Could not open selected file";
            await _dialogs.ShowErrorAsync("Could not open selected file",
                "The selected CSV could not be opened. Check the file and try again.", ex);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanValidate))]
    private Task ValidateAsync(CancellationToken cancellationToken) => ProcessAsync(true, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanImport))]
    private Task ImportAsync(CancellationToken cancellationToken) => ProcessAsync(false, cancellationToken);

    private async Task ProcessAsync(bool validationOnly, CancellationToken cancellationToken)
    {
        if (_selectedFileContents is null || SelectedStatus is null) return;
        IsBusy = true;
        IsCanceling = false;
        ResetResults();
        var contents = _selectedFileContents;
        var status = SelectedStatus.Status;
        var options = new ScalematesImportOptions(IncludeRowsWithoutLinks);
        _validation = null;
        var operation = _activeOperation = new object();
        StatusText = validationOnly ? "Validating selected file; no data is saved" : $"Importing {SelectedFileName}";
        var progress = new Progress<ScalematesImportProgress>(value =>
        {
            // Ignore callbacks queued by an earlier or already finished operation.
            if (!ReferenceEquals(_activeOperation, operation) || IsCanceling) return;
            ProgressText = $"{value.RowsRead} row(s) read; {value.ImportedRows} committed; "
                + $"{value.SkippedRows} skipped; {value.InvalidRows} invalid.";
        });
        try
        {
            // CSV parsing and SQLite calls may complete synchronously; keep Cancel responsive.
            var result = await Task.Run(async () =>
            {
                await using var stream = new MemoryStream(contents, writable: false);
                return validationOnly
                    ? await _importer.ValidateAsync(stream, cancellationToken, progress, options)
                    : await _importer.ImportAsync(stream, status, cancellationToken, progress, options);
            });
            _activeOperation = null;
            ApplyResult(result, validationOnly);
            if (!validationOnly && result.HasChanges) ImportCompleted?.Invoke(this, EventArgs.Empty);
            if (result.Failure is not null)
                await _dialogs.ShowErrorAsync(validationOnly ? "CSV validation stopped" : "Scalemates import stopped",
                    "Processing stopped before completion. Review the counts and export the error report. Committed data is kept.", result.Failure);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _activeOperation = null;
            StatusText = validationOnly ? "Validation canceled" : "Import canceled";
        }
        catch (Exception ex)
        {
            _activeOperation = null;
            StatusText = validationOnly ? "Validation failed" : "Import failed";
            await _dialogs.ShowErrorAsync(StatusText,
                "The operation could not be completed. Review the displayed result before retrying.", ex);
        }
        finally
        {
            _activeOperation = null;
            IsBusy = false;
            IsCanceling = false;
        }
    }

    private void ApplyResult(ScalematesImportResult result, bool validationOnly)
    {
        _lastReport = result;
        _lastWasValidation = validationOnly;
        TotalRows = result.TotalRows;
        ImportedRows = result.ImportedRows;
        SkippedExistingRows = result.SkippedExistingRows;
        SkippedMissingLinkRows = result.SkippedMissingLinkRows;
        InvalidRows = result.InvalidRows;
        foreach (var error in result.Errors) Errors.Add(error);
        OnPropertyChanged(nameof(HasErrors));
        ProgressText = string.Empty;
        var state = result.Outcome switch
        {
            ScalematesImportOutcome.Canceled => "canceled",
            ScalematesImportOutcome.Failed => "stopped",
            _ => result.InvalidRows > 0 ? "complete with invalid rows" : "complete"
        };
        StatusText = $"{(validationOnly ? "Validation" : "Import")} {state}";
        var counts = $"{TotalRows} row(s) read; {ImportedRows} kit(s) committed; "
            + $"{SkippedExistingRows} already imported; {SkippedMissingLinkRows} missing-link rows skipped; "
            + $"{InvalidRows} invalid; {result.CreatedLookupRows} lookup(s) created.";
        if (validationOnly)
        {
            _validation = result.Outcome == ScalematesImportOutcome.Canceled ? null : result;
            ValidationSummary = $"{result.ReadyRows} valid row(s) ready to add; "
                + $"{SkippedExistingRows} already imported; {InvalidRows} invalid; "
                + $"{result.MissingLinkRows} valid row(s) without links "
                + (IncludeRowsWithoutLinks ? "(included; retries can duplicate these)." : "(skipped for retry safety).")
                + (result.Outcome != ScalematesImportOutcome.Completed
                    ? " Validation did not reach the end. Only the readable prefix can be imported." : "")
                + " No kits or lookups were saved. Counts are a snapshot; import checks the catalog again.";
            ResultSummary = "Validation: " + counts;
        }
        else
        {
            ValidationSummary = "Validate the selected file again before retrying.";
            ResultSummary = counts + (result.Outcome == ScalematesImportOutcome.Completed ? ""
                : " Processing stopped before the end; committed data is kept. Later rows were not processed.");
        }
    }

    [RelayCommand(CanExecute = nameof(CanExportErrors))]
    private async Task ExportErrorsAsync(CancellationToken cancellationToken)
    {
        if (_lastReport is null) return;
        IsBusy = true;
        ReportLocation = string.Empty;
        try
        {
            var bytes = await ScalematesImportErrorReport.CreateAsync(
                SelectedFileName, _lastWasValidation, _lastReport, cancellationToken);
            var saved = await _fileSaveService.SaveAsync(bytes, "scalemates-import-errors.csv",
                ExportFileKind.Csv, null, cancellationToken);
            ReportLocation = saved.Outcome switch
            {
                ExportFileSaveOutcome.Saved => $"Error report saved: {saved.Location}",
                ExportFileSaveOutcome.Canceled => "Error report save canceled.",
                _ => "Error report was not saved. Choose a local destination."
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ReportLocation = "Error report save canceled.";
        }
        catch (Exception ex)
        {
            ReportLocation = "Error report could not be saved.";
            await _dialogs.ShowErrorAsync("Error report export failed",
                "The report could not be saved. Check the destination and try again.", ex);
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        IsCanceling = true;
        if (_activeOperation is not null)
            StatusText = "Canceling; waiting for the current operation. Committed data is kept.";
        SelectFileCommand.Cancel();
        ValidateCommand.Cancel();
        ImportCommand.Cancel();
        ExportErrorsCommand.Cancel();
    }

    private bool CanSelectFile() => !IsBusy;
    private bool CanValidate() => !IsBusy && HasSelectedFile;
    private bool CanImport() => !IsBusy && SelectedStatus is not null && _validation?.ReadyRows > 0;
    private bool CanExportErrors() => !IsBusy && _lastReport?.Errors.Count > 0;
    private bool CanCancel() => IsBusy && !IsCanceling;

    private void ResetResults()
    {
        TotalRows = ImportedRows = SkippedExistingRows = SkippedMissingLinkRows = InvalidRows = 0;
        ResultSummary = "Processing selected file.";
        ProgressText = ReportLocation = string.Empty;
        Errors.Clear();
        OnPropertyChanged(nameof(HasErrors));
    }

    partial void OnSelectedStatusChanged(KitStatusLookupItemDto? value) => ImportCommand.NotifyCanExecuteChanged();
    partial void OnIncludeRowsWithoutLinksChanged(bool value)
    {
        _validation = null;
        ValidationSummary = "Options changed. Validate the selected file before importing.";
        ImportCommand.NotifyCanExecuteChanged();
    }
    partial void OnIsCancelingChanged(bool value) => CancelCommand.NotifyCanExecuteChanged();
    partial void OnIsBusyChanged(bool value)
    {
        SelectFileCommand.NotifyCanExecuteChanged();
        ValidateCommand.NotifyCanExecuteChanged();
        ImportCommand.NotifyCanExecuteChanged();
        ExportErrorsCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanEditOptions));
    }
}
