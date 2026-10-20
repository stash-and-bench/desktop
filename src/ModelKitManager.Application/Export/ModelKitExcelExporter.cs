using ClosedXML.Excel;
using ModelKitManager.Application.Workshop;

namespace ModelKitManager.Application.Export;

internal sealed class ModelKitExcelExporter : IModelKitExcelExporter
{
    private const string DateFormat = "yyyy-mm-dd";
    private const string DateTimeOffsetFormat = "yyyy-mm-dd hh:mm:ss";
    private const string NumberFormat = "#,##0.00";
    private const string ModelKitsWorksheetName = "Model Kits";

    private static readonly string[] ToolHeaders =
    [
        "Id",
        "Name",
        "Category",
        "Manufacturer",
        "Product Code",
        "Quantity",
        "Status",
        "Condition",
        "Storage Location",
        "Purchase Date",
        "Seller",
        "Original Cost",
        "Original Currency",
        "Product URL",
        "Serial Number",
        "Warranty Expiration",
        "Maintenance Tracking Enabled",
        "Last Maintenance Date",
        "Next Maintenance Date",
        "Notes",
        "Cost USD",
        "Cost EUR",
        "Cost Local",
        "Local Currency Code",
        "Exchange Rate Updated At"
    ];

    private static readonly string[] MaintenanceHeaders =
    [
        "Id",
        "Tool Id",
        "Tool Name",
        "Maintenance Date",
        "Maintenance Type",
        "Description",
        "Parts Replaced",
        "Cost",
        "Currency",
        "Performed By",
        "Next Maintenance Date",
        "Notes",
        "Cost USD",
        "Cost EUR",
        "Cost Local",
        "Local Currency Code",
        "Exchange Rate Updated At"
    ];

    private static readonly string[] ConsumableHeaders =
    [
        "Id",
        "Name",
        "Category",
        "Manufacturer",
        "Product Code",
        "Tracking Mode",
        "Current Quantity",
        "Quantity Unit",
        "Approximate Level",
        "Minimum Quantity",
        "Target Quantity",
        "Stock Status",
        "Package Size",
        "Storage Location",
        "Seller",
        "Purchase Date",
        "Opened Date",
        "Expiration Date",
        "Expiration Status",
        "Notes",
        "Has Photo",
        "Photo Content Type",
        "Photo Width",
        "Photo Height",
        "Photo Size Bytes",
        "Original Cost Amount",
        "Original Cost Currency",
        "Cost USD",
        "Cost EUR",
        "Cost Local",
        "Local Currency Code",
        "Exchange Rate Updated At"
    ];

    private static readonly string[] RelationshipHeaders =
    [
        "Tool Id",
        "Tool Name",
        "Consumable Id",
        "Consumable Name",
        "Relationship Type",
        "Notes"
    ];

    private static readonly string[] LookupHeaders =
    [
        "Id",
        "Name",
        "Description",
        "Sort Order",
        "Active"
    ];

    private readonly IModelKitExportRowProvider _modelKitRows;
    private readonly IWorkshopReportingService _workshopReporting;

    public ModelKitExcelExporter(
        IModelKitExportRowProvider modelKitRows,
        IWorkshopReportingService workshopReporting)
    {
        _modelKitRows = modelKitRows;
        _workshopReporting = workshopReporting;
    }

    public async Task<byte[]> ExportAsync(CancellationToken cancellationToken)
    {
        var modelKitRowsTask = _modelKitRows.ListAsync(cancellationToken);
        var workshopDataTask =
            _workshopReporting.GetExportDataAsync(cancellationToken);
        await Task.WhenAll(modelKitRowsTask, workshopDataTask);

        cancellationToken.ThrowIfCancellationRequested();

        var modelKitRows = await modelKitRowsTask;
        var workshopData = await workshopDataTask;

        using var workbook = new XLWorkbook();
        WriteModelKitsWorksheet(workbook, modelKitRows, cancellationToken);
        WriteToolsWorksheet(workbook, workshopData.Tools, cancellationToken);
        WriteMaintenanceWorksheet(
            workbook,
            workshopData.MaintenanceRecords,
            cancellationToken);
        WriteConsumablesWorksheet(
            workbook,
            workshopData.Consumables,
            cancellationToken);
        WriteRelationshipsWorksheet(
            workbook,
            workshopData.Relationships,
            cancellationToken);
        WriteLookupWorksheet(
            workbook,
            "Tool Categories",
            workshopData.ToolCategories,
            cancellationToken);
        WriteLookupWorksheet(
            workbook,
            "Consumable Categories",
            workshopData.ConsumableCategories,
            cancellationToken);
        WriteLookupWorksheet(
            workbook,
            "Storage Locations",
            workshopData.StorageLocations,
            cancellationToken);

        using var stream = new MemoryStream();
        cancellationToken.ThrowIfCancellationRequested();
        workbook.SaveAs(stream);
        cancellationToken.ThrowIfCancellationRequested();

        return stream.ToArray();
    }

    private void WriteModelKitsWorksheet(
        XLWorkbook workbook,
        IReadOnlyList<ModelKitExportRow> rows,
        CancellationToken cancellationToken)
    {
        var headers =
            ModelKitExportColumns.CreateHeaders();
        var worksheet = PrepareWorksheet(
            workbook,
            ModelKitsWorksheetName,
            headers);

        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var rowNumber = index + 2;
            var row = rows[index];

            worksheet.Cell(rowNumber, ModelKitExportColumns.Name).Value =
                row.Name;
            worksheet.Cell(rowNumber, ModelKitExportColumns.Manufacturer).Value =
                row.Manufacturer;
            worksheet.Cell(
                rowNumber,
                ModelKitExportColumns.ManufacturerCode).Value =
                row.ManufacturerCode;
            worksheet.Cell(rowNumber, ModelKitExportColumns.Scale).Value =
                row.Scale;
            worksheet.Cell(rowNumber, ModelKitExportColumns.KitKind).Value =
                row.KitKind;
            worksheet.Cell(rowNumber, ModelKitExportColumns.Status).Value =
                row.Status;
            SetDate(
                worksheet.Cell(rowNumber, ModelKitExportColumns.BoughtDate),
                row.BoughtDate);
            worksheet.Cell(rowNumber, ModelKitExportColumns.Seller).Value =
                row.Seller;
            SetDecimal(
                worksheet.Cell(
                    rowNumber,
                    ModelKitExportColumns.OriginalCostAmount),
                row.OriginalCostAmount);
            worksheet.Cell(
                rowNumber,
                ModelKitExportColumns.OriginalCostCurrency).Value =
                row.OriginalCostCurrency;
            SetDecimal(
                worksheet.Cell(rowNumber, ModelKitExportColumns.CostUsd),
                row.CostUsd);
            SetDecimal(
                worksheet.Cell(rowNumber, ModelKitExportColumns.CostEur),
                row.CostEur);
            SetDecimal(
                worksheet.Cell(rowNumber, ModelKitExportColumns.CostLocal),
                row.CostLocal);
            worksheet.Cell(rowNumber, ModelKitExportColumns.LocalCurrencyCode).Value =
                row.LocalCurrencyCode;
            SetDateTimeOffset(
                worksheet.Cell(
                    rowNumber,
                    ModelKitExportColumns.ExchangeRateUpdatedAt),
                row.ExchangeRateUpdatedAt);
            SetExternalLink(
                worksheet.Cell(rowNumber, ModelKitExportColumns.ExternalUrl),
                row.ExternalUrl);
            worksheet.Cell(rowNumber, ModelKitExportColumns.Notes).Value =
                row.Notes;
        }

        ApplyWorksheetFormatting(worksheet, headers.Length);
    }

    private static void WriteToolsWorksheet(
        XLWorkbook workbook,
        IReadOnlyList<ToolExportRow> rows,
        CancellationToken cancellationToken)
    {
        var worksheet = PrepareWorksheet(workbook, "Tools", ToolHeaders);

        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowNumber = index + 2;
            var row = rows[index];

            SetCellValues(
                worksheet,
                rowNumber,
                row.Id,
                row.Name,
                row.Category,
                row.Manufacturer,
                row.ProductCode,
                row.Quantity,
                ToDisplayName(row.Status),
                ToDisplayName(row.Condition),
                row.StorageLocation);
            SetDate(worksheet.Cell(rowNumber, 10), row.PurchaseDate);
            worksheet.Cell(rowNumber, 11).Value = row.Seller;
            SetDecimal(worksheet.Cell(rowNumber, 12), row.OriginalCostAmount);
            worksheet.Cell(rowNumber, 13).Value =
                row.OriginalCostCurrency?.Value;
            SetExternalLink(worksheet.Cell(rowNumber, 14), row.ProductUrl);
            worksheet.Cell(rowNumber, 15).Value = row.SerialNumber;
            SetDate(
                worksheet.Cell(rowNumber, 16),
                row.WarrantyExpirationDate);
            worksheet.Cell(rowNumber, 17).Value =
                row.IsMaintenanceTrackingEnabled ? "Yes" : "No";
            SetDate(worksheet.Cell(rowNumber, 18), row.LastMaintenanceDate);
            SetDate(worksheet.Cell(rowNumber, 19), row.NextMaintenanceDate);
            worksheet.Cell(rowNumber, 20).Value = row.Notes;
            WriteConvertedCosts(worksheet, rowNumber, 21,
                row.CostUsd, row.CostEur, row.CostLocal,
                row.LocalCurrencyCode, row.ExchangeRateUpdatedAt);
        }

        ApplyWorksheetFormatting(worksheet, ToolHeaders.Length);
    }

    private static void SetNullableInt(IXLCell cell, int? value)
    {
        if (value.HasValue)
        {
            cell.Value = value.Value;
        }
    }

    private static void WriteMaintenanceWorksheet(
        XLWorkbook workbook,
        IReadOnlyList<ToolMaintenanceExportRow> rows,
        CancellationToken cancellationToken)
    {
        var worksheet = PrepareWorksheet(
            workbook,
            "Tool Maintenance",
            MaintenanceHeaders);

        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowNumber = index + 2;
            var row = rows[index];

            SetCellValues(
                worksheet,
                rowNumber,
                row.Id,
                row.ToolId,
                row.ToolName);
            SetDate(worksheet.Cell(rowNumber, 4), row.MaintenanceDate);
            SetCellValuesAt(
                worksheet,
                rowNumber,
                5,
                ToDisplayName(row.MaintenanceType),
                row.Description,
                row.PartsReplaced);
            SetDecimal(worksheet.Cell(rowNumber, 8), row.OriginalCostAmount);
            worksheet.Cell(rowNumber, 9).Value =
                row.OriginalCostCurrency?.Value;
            worksheet.Cell(rowNumber, 10).Value = row.PerformedBy;
            SetDate(worksheet.Cell(rowNumber, 11), row.NextMaintenanceDate);
            worksheet.Cell(rowNumber, 12).Value = row.Notes;
            WriteConvertedCosts(worksheet, rowNumber, 13,
                row.CostUsd, row.CostEur, row.CostLocal,
                row.LocalCurrencyCode, row.ExchangeRateUpdatedAt);
        }

        ApplyWorksheetFormatting(worksheet, MaintenanceHeaders.Length);
    }

    private static void WriteConsumablesWorksheet(
        XLWorkbook workbook,
        IReadOnlyList<ConsumableExportRow> rows,
        CancellationToken cancellationToken)
    {
        var worksheet = PrepareWorksheet(
            workbook,
            "Consumables",
            ConsumableHeaders);

        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowNumber = index + 2;
            var row = rows[index];

            SetCellValues(
                worksheet,
                rowNumber,
                row.Id,
                row.Name,
                row.Category,
                row.Manufacturer,
                row.ProductCode,
                ToDisplayName(row.TrackingMode));
            SetDecimal(worksheet.Cell(rowNumber, 7), row.CurrentQuantity);
            worksheet.Cell(rowNumber, 8).Value =
                row.QuantityUnit.HasValue
                    ? ToDisplayName(row.QuantityUnit.Value)
                    : null;
            worksheet.Cell(rowNumber, 9).Value =
                row.ApproximateLevel.HasValue
                    ? ToDisplayName(row.ApproximateLevel.Value)
                    : null;
            SetDecimal(worksheet.Cell(rowNumber, 10), row.MinimumQuantity);
            SetDecimal(worksheet.Cell(rowNumber, 11), row.TargetQuantity);
            worksheet.Cell(rowNumber, 12).Value =
                ToDisplayName(row.StockState);
            SetDecimal(worksheet.Cell(rowNumber, 13), row.PackageSize);
            SetCellValuesAt(
                worksheet,
                rowNumber,
                14,
                row.StorageLocation,
                row.Seller);
            SetDate(worksheet.Cell(rowNumber, 16), row.PurchaseDate);
            SetDate(worksheet.Cell(rowNumber, 17), row.OpenedDate);
            SetDate(worksheet.Cell(rowNumber, 18), row.ExpirationDate);
            worksheet.Cell(rowNumber, 19).Value =
                ToDisplayName(row.ExpirationState);
            worksheet.Cell(rowNumber, 20).Value = row.Notes;
            worksheet.Cell(rowNumber, 21).Value = row.HasPhoto;
            worksheet.Cell(rowNumber, 22).Value = row.PhotoContentType;
            SetNullableInt(worksheet.Cell(rowNumber, 23), row.PhotoWidth);
            SetNullableInt(worksheet.Cell(rowNumber, 24), row.PhotoHeight);
            SetNullableInt(worksheet.Cell(rowNumber, 25), row.PhotoSizeBytes);
            SetDecimal(worksheet.Cell(rowNumber, 26), row.OriginalCostAmount);
            worksheet.Cell(rowNumber, 27).Value = row.OriginalCostCurrency?.Value;
            WriteConvertedCosts(worksheet, rowNumber, 28,
                row.CostUsd, row.CostEur, row.CostLocal,
                row.LocalCurrencyCode, row.ExchangeRateUpdatedAt);
        }

        ApplyWorksheetFormatting(worksheet, ConsumableHeaders.Length);
    }

    private static void WriteConvertedCosts(
        IXLWorksheet worksheet, int row, int column,
        decimal? costUsd, decimal? costEur, decimal? costLocal,
        string? localCurrencyCode, DateTimeOffset? updatedAt)
    {
        SetDecimal(worksheet.Cell(row, column), costUsd);
        SetDecimal(worksheet.Cell(row, column + 1), costEur);
        SetDecimal(worksheet.Cell(row, column + 2), costLocal);
        worksheet.Cell(row, column + 3).Value = localCurrencyCode;
        SetDateTimeOffset(worksheet.Cell(row, column + 4), updatedAt);
    }

    private static void WriteRelationshipsWorksheet(
        XLWorkbook workbook,
        IReadOnlyList<ToolConsumableExportRow> rows,
        CancellationToken cancellationToken)
    {
        var worksheet = PrepareWorksheet(
            workbook,
            "Tool Consumable Relationships",
            RelationshipHeaders);

        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = rows[index];

            SetCellValues(
                worksheet,
                index + 2,
                row.ToolId,
                row.ToolName,
                row.ConsumableId,
                row.ConsumableName,
                ToDisplayName(row.RelationshipType),
                row.Notes);
        }

        ApplyWorksheetFormatting(worksheet, RelationshipHeaders.Length);
    }

    private static void WriteLookupWorksheet(
        XLWorkbook workbook,
        string worksheetName,
        IReadOnlyList<WorkshopLookupExportRow> rows,
        CancellationToken cancellationToken)
    {
        var worksheet = PrepareWorksheet(
            workbook,
            worksheetName,
            LookupHeaders);

        for (var index = 0; index < rows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = rows[index];

            SetCellValues(
                worksheet,
                index + 2,
                row.Id,
                row.Name,
                row.Description,
                row.SortOrder,
                row.IsActive ? "Yes" : "No");
        }

        ApplyWorksheetFormatting(worksheet, LookupHeaders.Length);
    }

    private static IXLWorksheet PrepareWorksheet(
        XLWorkbook workbook,
        string worksheetName,
        IReadOnlyList<string> headers)
    {
        var worksheet = workbook.Worksheets.Add(worksheetName);

        for (var index = 0; index < headers.Count; index++)
        {
            worksheet.Cell(1, index + 1).Value = headers[index];
        }

        var headerRange = worksheet.Range(1, 1, 1, headers.Count);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF2F0");

        return worksheet;
    }

    private static void SetCellValues(
        IXLWorksheet worksheet,
        int rowNumber,
        params object?[] values)
    {
        SetCellValuesAt(worksheet, rowNumber, 1, values);
    }

    private static void SetCellValuesAt(
        IXLWorksheet worksheet,
        int rowNumber,
        int startColumn,
        params object?[] values)
    {
        for (var index = 0; index < values.Length; index++)
        {
            var cell = worksheet.Cell(rowNumber, startColumn + index);
            switch (values[index])
            {
                case int integer:
                    cell.Value = integer;
                    break;
                case string text:
                    cell.Value = text;
                    break;
            }
        }
    }

    private static void ApplyWorksheetFormatting(
        IXLWorksheet worksheet,
        int columnCount)
    {
        var rowCount = Math.Max(
            1,
            worksheet.LastRowUsed()?.RowNumber() ?? 1);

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
        cell.Style.NumberFormat.Format = NumberFormat;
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

    private static string ToDisplayName<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        var name = value.ToString();
        if (name.Length == 0)
        {
            return name;
        }

        var characters = new List<char>(name.Length + 4) { name[0] };
        for (var index = 1; index < name.Length; index++)
        {
            if (char.IsUpper(name[index]) && !char.IsUpper(name[index - 1]))
            {
                characters.Add(' ');
            }

            characters.Add(char.ToLowerInvariant(name[index]));
        }

        return new string(characters.ToArray());
    }
}
