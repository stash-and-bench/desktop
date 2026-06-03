using ClosedXML.Excel;
using ModelKitManager.Application.Currencies;

namespace ModelKitManager.Application.Export;

internal sealed class ModelKitExcelExporter(
    IModelKitExportRowProvider rows,
    CurrencyOptions currencyOptions)
    : IModelKitExcelExporter
{
    private const string DateFormat = "yyyy-mm-dd";
    private const string DateTimeOffsetFormat = "yyyy-mm-dd hh:mm:ss";
    private const string CurrencyFormat = "#,##0.00";
    private const string WorksheetName = "Model Kits";

    public async Task<byte[]> ExportAsync(CancellationToken cancellationToken)
    {
        CurrencyOptionsValidator.ValidateAndNormalize(currencyOptions);
        var exportRows = await rows.ListAsync(cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add(WorksheetName);

        var headers = ModelKitExportColumns.CreateHeaders(currencyOptions.LocalCurrency);

        WriteHeader(worksheet, headers);
        WriteRows(worksheet, exportRows, cancellationToken);
        ApplyWorksheetFormatting(worksheet, headers.Length);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        return stream.ToArray();
    }

    private static void WriteHeader(
        IXLWorksheet worksheet,
        IReadOnlyList<string> headers)
    {
        for (var index = 0; index < headers.Count; index++)
        {
            worksheet.Cell(1, index + 1).Value = headers[index];
        }

        var headerRange = worksheet.Range(1, 1, 1, headers.Count);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF2F0");
    }

    private static void WriteRows(
        IXLWorksheet worksheet,
        IReadOnlyList<ModelKitExportRow> rows,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var rowNumber = index + 2;
            var row = rows[index];

            worksheet.Cell(rowNumber, ModelKitExportColumns.Name).Value = row.Name;
            worksheet.Cell(rowNumber, ModelKitExportColumns.Manufacturer).Value = row.Manufacturer;
            worksheet.Cell(rowNumber, ModelKitExportColumns.ManufacturerCode).Value = row.ManufacturerCode;
            worksheet.Cell(rowNumber, ModelKitExportColumns.Scale).Value = row.Scale;
            worksheet.Cell(rowNumber, ModelKitExportColumns.KitKind).Value = row.KitKind;
            worksheet.Cell(rowNumber, ModelKitExportColumns.Status).Value = row.Status;
            SetDate(worksheet.Cell(rowNumber, ModelKitExportColumns.BoughtDate), row.BoughtDate);
            worksheet.Cell(rowNumber, ModelKitExportColumns.Seller).Value = row.Seller;
            SetDecimal(worksheet.Cell(rowNumber, ModelKitExportColumns.OriginalCostAmount), row.OriginalCostAmount);
            worksheet.Cell(rowNumber, ModelKitExportColumns.OriginalCostCurrency).Value = row.OriginalCostCurrency;
            SetDecimal(worksheet.Cell(rowNumber, ModelKitExportColumns.CostUsd), row.CostUsd);
            SetDecimal(worksheet.Cell(rowNumber, ModelKitExportColumns.CostEur), row.CostEur);
            SetDecimal(worksheet.Cell(rowNumber, ModelKitExportColumns.CostLocal), row.CostLocal);
            SetDateTimeOffset(worksheet.Cell(rowNumber, ModelKitExportColumns.ExchangeRateUpdatedAt), row.ExchangeRateUpdatedAt);
            SetExternalLink(worksheet.Cell(rowNumber, ModelKitExportColumns.ExternalUrl), row.ExternalUrl);
            worksheet.Cell(rowNumber, ModelKitExportColumns.Notes).Value = row.Notes;
        }
    }

    private static void ApplyWorksheetFormatting(
        IXLWorksheet worksheet,
        int columnCount)
    {
        var rowCount = Math.Max(1, worksheet.LastRowUsed()?.RowNumber() ?? 1);

        worksheet.Range(1, 1, rowCount, columnCount).SetAutoFilter();
        worksheet.SheetView.FreezeRows(1);
        worksheet.Columns(1, columnCount).AdjustToContents();
    }

    private static void SetDate(IXLCell cell, DateOnly? value)
    {
        if (!value.HasValue)
        {
            return;
        }

        cell.Value = value.Value.ToDateTime(TimeOnly.MinValue);
        cell.Style.DateFormat.Format = DateFormat;
    }

    private static void SetDateTimeOffset(IXLCell cell, DateTimeOffset? value)
    {
        if (!value.HasValue)
        {
            return;
        }

        cell.Value = value.Value.DateTime;
        cell.Style.DateFormat.Format = DateTimeOffsetFormat;
    }

    private static void SetDecimal(IXLCell cell, decimal? value)
    {
        if (!value.HasValue)
        {
            return;
        }

        cell.Value = value.Value;
        cell.Style.NumberFormat.Format = CurrencyFormat;
    }

    private static void SetExternalLink(IXLCell cell, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        cell.Value = value;

        if (Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            cell.SetHyperlink(new XLHyperlink(uri));
            cell.Style.Font.FontColor = XLColor.Blue;
            cell.Style.Font.Underline = XLFontUnderlineValues.Single;
        }
    }
}
