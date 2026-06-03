using System.Globalization;
using ModelKitManager.Application.Currencies;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModelKitManager.Application.Export;
using ModelKitManager.Desktop.Services;

namespace ModelKitManager.Desktop.ViewModels;

public sealed partial class ExportViewModel : PageViewModelBase
{
    private readonly IModelKitExcelExporter _excelExporter;
    private readonly IModelKitCsvExporter _csvExporter;
    private readonly IExportFileSaveService _fileSaveService;
    private readonly IUserDialogService _dialogs;
    private readonly CurrencyOptions _currencyOptions;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string statusText = "Ready to export";

    public ExportViewModel(
        IModelKitExcelExporter excelExporter,
        IModelKitCsvExporter csvExporter,
        IExportFileSaveService fileSaveService,
        IUserDialogService dialogs,
        CurrencyOptions currencyOptions)
        : base("Export", "Data export")
    {
        _excelExporter = excelExporter;
        _csvExporter = csvExporter;
        _fileSaveService = fileSaveService;
        _dialogs = dialogs;
        _currencyOptions = currencyOptions;
        CurrencyOptionsValidator.ValidateAndNormalize(_currencyOptions);
    }

    public string ExportColumnsText =>
        "Name, Manufacturer, Manufacturer Code, Scale, Kit Type / Kind, Status, Bought Date, Seller, "
        + "Original Cost Amount, Original Cost Currency, Cost USD, Cost EUR, "
        + $"Cost {_currencyOptions.LocalCurrency}, Exchange Rate Updated At, External Link, Notes.";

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
        StatusText = $"Creating {formatLabel} export";

        try
        {
            var contents = await exporter(cancellationToken);
            var suggestedFileName = CreateFileName(extension);

            StatusText = $"Choose where to save {suggestedFileName}";
            var saveResult = await _fileSaveService.SaveAsync(contents, suggestedFileName, fileKind, cancellationToken);

            StatusText = saveResult.Saved
                ? $"{formatLabel} export saved to {saveResult.Location}"
                : $"{formatLabel} export canceled";
        }
        catch (OperationCanceledException)
        {
            StatusText = $"{formatLabel} export canceled";
        }
        catch (Exception ex)
        {
            StatusText = $"{formatLabel} export failed";
            await _dialogs.ShowErrorAsync($"{formatLabel} export failed", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanExport()
    {
        return !IsBusy;
    }

    private static string CreateFileName(string extension)
    {
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

        return $"model-kits-{timestamp}.{extension}";
    }

    partial void OnIsBusyChanged(bool value)
    {
        ExportExcelCommand.NotifyCanExecuteChanged();
        ExportCsvCommand.NotifyCanExecuteChanged();
    }
}
