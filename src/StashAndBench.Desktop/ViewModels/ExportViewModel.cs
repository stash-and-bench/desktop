using System.Globalization;
using StashAndBench.Application.Currencies;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StashAndBench.Application.Configuration;
using StashAndBench.Application.Export;
using StashAndBench.Desktop.Services;

namespace StashAndBench.Desktop.ViewModels;

public sealed partial class ExportViewModel : PageViewModelBase
{
    private readonly IModelKitExcelExporter _excelExporter;
    private readonly IModelKitCsvExporter _csvExporter;
    private readonly IExportFileSaveService _fileSaveService;
    private readonly IUserDialogService _dialogs;
    private readonly CurrencyOptions _currencyOptions;
    private readonly TimeProvider _timeProvider;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string statusText = "Ready to export";

    [ObservableProperty]
    private bool isCanceling;

    [ObservableProperty]
    private bool isProgressIndeterminate = true;

    [ObservableProperty]
    private double progressValue;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSavedLocation))]
    private string savedLocation = string.Empty;

    private object? _activeExport;

    public bool HasSavedLocation => !string.IsNullOrEmpty(SavedLocation);

    public ExportViewModel(
        IModelKitExcelExporter excelExporter,
        IModelKitCsvExporter csvExporter,
        IExportFileSaveService fileSaveService,
        IUserDialogService dialogs,
        CurrencyOptions options,
        TimeProvider timeProvider)
        : base("Export", "Data export")
    {
        _excelExporter = excelExporter;
        _csvExporter = csvExporter;
        _fileSaveService = fileSaveService;
        _dialogs = dialogs;
        _currencyOptions = options;
        _timeProvider = timeProvider;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
    }

    public string ExportColumnsText =>
        "Excel creates one workbook with Model Kits, Tools, Tool Maintenance, "
        + "Consumables, Tool Consumable Relationships, Tool Categories, "
        + "Consumable Categories, and Storage Locations sheets. "
        + "CSV remains a Model Kits-only export.";

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportExcelAsync(CancellationToken cancellationToken)
    {
        await ExportAsync(
            "Excel",
            "xlsx",
            ExportFileKind.Excel,
            _excelExporter.ExportAsync,
            cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportCsvAsync(CancellationToken cancellationToken)
    {
        await ExportAsync(
            "CSV",
            "csv",
            ExportFileKind.Csv,
            _csvExporter.ExportAsync,
            cancellationToken);
    }

    private async Task ExportAsync(
        string formatLabel,
        string extension,
        ExportFileKind fileKind,
        Func<CancellationToken, Task<byte[]>> exporter,
        CancellationToken cancellationToken)
    {
        IsBusy = true;
        IsCanceling = false;
        SavedLocation = string.Empty;
        IsProgressIndeterminate = true;
        ProgressValue = 0;
        StatusText = $"Creating {formatLabel} export";
        var operation = _activeExport = new object();
        var progress = new Progress<ExportSaveProgress>(value =>
        {
            // Progress posts to the captured UI context. Ignore queued reports after completion/cancel.
            if (!ReferenceEquals(_activeExport, operation) || IsCanceling) return;
            IsProgressIndeterminate = value.Stage != ExportSaveStage.Writing || value.TotalBytes == 0;
            ProgressValue = value.TotalBytes == 0 ? 0 : 100d * value.BytesWritten / value.TotalBytes;
            StatusText = value.Stage switch
            {
                ExportSaveStage.SelectingDestination => $"Choose where to save the {formatLabel} export",
                ExportSaveStage.Writing => $"Saving {formatLabel} export ({ProgressValue:0}%)",
                ExportSaveStage.Flushing => $"Finishing {formatLabel} export; waiting for disk writes",
                ExportSaveStage.Committing => $"Finalizing {formatLabel} export",
                _ => StatusText
            };
        });

        try
        {
            // Workbook serialization is synchronous and can be lengthy. Keep the UI and Cancel responsive.
            var contents = await Task.Run(() => exporter(cancellationToken), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var suggestedFileName = CreateFileName(extension);

            StatusText = $"Choose where to save {suggestedFileName}";
            var saveResult = await _fileSaveService.SaveAsync(contents, suggestedFileName, fileKind, progress, cancellationToken);
            _activeExport = null;

            switch (saveResult.Outcome)
            {
                case ExportFileSaveOutcome.Saved:
                    SavedLocation = saveResult.Location!;
                    ProgressValue = 100;
                    StatusText = $"{formatLabel} export saved ({FormatSize(contents.LongLength)}).";
                    break;
                case ExportFileSaveOutcome.Canceled:
                    StatusText = $"{formatLabel} export canceled. Existing files were left unchanged.";
                    break;
                case ExportFileSaveOutcome.UnsupportedDestination:
                    StatusText = $"{formatLabel} export was not saved. Existing files were left unchanged.";
                    await _dialogs.ShowErrorAsync("Choose a local export destination",
                        $"{saveResult.Location} is provided by storage that does not support safe replacement. "
                        + "Choose a local folder and export again. Existing files were left unchanged.");
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            _activeExport = null;
            StatusText = $"{formatLabel} export canceled. Existing files were left unchanged.";
        }
        catch (ExportFileSaveException ex)
        {
            _activeExport = null;
            StatusText = $"{formatLabel} export failed. The destination was left unchanged.";
            await _dialogs.ShowErrorAsync($"{formatLabel} export failed",
                $"{StatusText}\n\nDestination: {ex.Location}\n\n"
                + "Check free disk space, write permissions, and whether the file is open in another application, then try again.", ex);
        }
        catch (Exception ex)
        {
            _activeExport = null;
            StatusText = $"{formatLabel} export failed";
            await _dialogs.ShowErrorAsync(
                $"{formatLabel} export failed",
                "The export could not be completed. Check the destination before trying again.",
                ex);
        }
        finally
        {
            _activeExport = null;
            IsBusy = false;
            IsCanceling = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancelExport))]
    private void CancelExport()
    {
        IsCanceling = true;
        StatusText = "Canceling export; waiting for the current operation to finish";
        ExportExcelCommand.Cancel();
        ExportCsvCommand.Cancel();
    }

    private bool CanCancelExport() => IsBusy && !IsCanceling;

    private static string FormatSize(long bytes) => bytes < 1024
        ? $"{bytes:N0} B"
        : $"{bytes / 1024d:N1} KB";

    private bool CanExport()
    {
        return !IsBusy;
    }

    private string CreateFileName(string extension)
    {
        var timestamp = _timeProvider.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

        return $"{ApplicationPaths.FileNameStem}-{timestamp}.{extension}";
    }

    partial void OnIsBusyChanged(bool value)
    {
        ExportExcelCommand.NotifyCanExecuteChanged();
        ExportCsvCommand.NotifyCanExecuteChanged();
        CancelExportCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsCancelingChanged(bool value) => CancelExportCommand.NotifyCanExecuteChanged();
}
