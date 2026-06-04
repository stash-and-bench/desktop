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
    private readonly IScalematesCsvImporter _importer;
    private byte[]? _selectedFileContents;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string selectedFileName = "No file selected";

    [ObservableProperty]
    private string selectedFileLocation = "Choose a Scalemates My stash CSV export.";

    [ObservableProperty]
    private KitStatusLookupItemDto? selectedStatus;

    [ObservableProperty]
    private string statusText = "Ready to select a file";

    [ObservableProperty]
    private string resultSummary = "No import has been run yet.";

    [ObservableProperty]
    private int totalRows;

    [ObservableProperty]
    private int importedRows;

    [ObservableProperty]
    private int skippedExistingRows;

    [ObservableProperty]
    private int invalidRows;

    public ImportViewModel(
        IScalematesCsvImporter importer,
        IImportFileOpenService fileOpenService,
        IKitLookupService lookups,
        IUserDialogService dialogs)
        : base("Import", "Scalemates data import")
    {
        _importer = importer;
        _fileOpenService = fileOpenService;
        _dialogs = dialogs;

        foreach (var status in lookups.ListKitStatuses())
        {
            Statuses.Add(status);
        }

        SelectedStatus = Statuses.FirstOrDefault(status => status.Status == KitStatus.Backlog);
    }

    public event EventHandler? ImportCompleted;

    public ObservableCollection<KitStatusLookupItemDto> Statuses { get; } = new();

    public ObservableCollection<ScalematesImportRowError> Errors { get; } = new();

    public bool HasSelectedFile => _selectedFileContents is not null;

    public bool HasErrors => Errors.Count > 0;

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
            StatusText = "Ready to import";
            ResetResults();
            OnPropertyChanged(nameof(HasSelectedFile));
            ImportCommand.NotifyCanExecuteChanged();
        }
        catch (OperationCanceledException)
        {
            StatusText = "File selection canceled";
        }
        catch (Exception ex)
        {
            StatusText = "Could not open selected file";
            await _dialogs.ShowErrorAsync("Could not open selected file", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanImport))]
    private async Task ImportAsync(CancellationToken cancellationToken)
    {
        if (_selectedFileContents is null || SelectedStatus is null)
        {
            return;
        }

        IsBusy = true;
        StatusText = $"Importing {SelectedFileName}";
        ResetResults();

        try
        {
            await using var stream = new MemoryStream(_selectedFileContents, writable: false);
            var result = await _importer.ImportAsync(stream, SelectedStatus.Status, cancellationToken);

            TotalRows = result.TotalRows;
            ImportedRows = result.ImportedRows;
            SkippedExistingRows = result.SkippedExistingRows;
            InvalidRows = result.InvalidRows;

            foreach (var error in result.Errors)
            {
                Errors.Add(error);
            }

            ResultSummary = $"Imported {ImportedRows} of {TotalRows} row(s). "
                + $"Skipped {SkippedExistingRows} already imported row(s) and {InvalidRows} invalid row(s).";
            StatusText = InvalidRows == 0 ? "Import complete" : "Import complete with invalid rows";
            OnPropertyChanged(nameof(HasErrors));

            if (ImportedRows > 0)
            {
                ImportCompleted?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (OperationCanceledException)
        {
            StatusText = "Import canceled";
        }
        catch (Exception ex)
        {
            StatusText = "Import failed";
            await _dialogs.ShowErrorAsync("Scalemates import failed", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanSelectFile()
    {
        return !IsBusy;
    }

    private bool CanImport()
    {
        return !IsBusy && _selectedFileContents is not null && SelectedStatus is not null;
    }

    private void ResetResults()
    {
        TotalRows = 0;
        ImportedRows = 0;
        SkippedExistingRows = 0;
        InvalidRows = 0;
        ResultSummary = "No import has been run for the selected file.";
        Errors.Clear();
        OnPropertyChanged(nameof(HasErrors));
    }

    partial void OnSelectedStatusChanged(KitStatusLookupItemDto? value)
    {
        ImportCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsBusyChanged(bool value)
    {
        SelectFileCommand.NotifyCanExecuteChanged();
        ImportCommand.NotifyCanExecuteChanged();
    }
}
