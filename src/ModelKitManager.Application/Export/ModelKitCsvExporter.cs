using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using ModelKitManager.Application.Currencies;

namespace ModelKitManager.Application.Export;

internal sealed class ModelKitCsvExporter(
    IModelKitExportRowProvider rows,
    CurrencyOptions currencyOptions)
    : IModelKitCsvExporter
{
    private static readonly Encoding Utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public async Task<byte[]> ExportAsync(CancellationToken cancellationToken)
    {
        CurrencyOptionsValidator.ValidateAndNormalize(currencyOptions);
        var exportRows = await rows.ListAsync(cancellationToken);

        await using var stream = new MemoryStream();
        await using var writer = new StreamWriter(stream, Utf8WithBom, leaveOpen: true);
        await using var csv = new CsvWriter(writer, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = ",",
            HasHeaderRecord = true
        });

        foreach (var header in ModelKitExportColumns.CreateHeaders(currencyOptions.LocalCurrency))
        {
            csv.WriteField(header);
        }

        await csv.NextRecordAsync();

        foreach (var row in exportRows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            csv.WriteField(row.Name);
            csv.WriteField(row.Manufacturer);
            csv.WriteField(row.ManufacturerCode);
            csv.WriteField(row.Scale);
            csv.WriteField(row.KitKind);
            csv.WriteField(row.Status);
            csv.WriteField(FormatDate(row.BoughtDate));
            csv.WriteField(row.Seller);
            csv.WriteField(FormatDecimal(row.OriginalCostAmount));
            csv.WriteField(row.OriginalCostCurrency);
            csv.WriteField(FormatDecimal(row.CostUsd));
            csv.WriteField(FormatDecimal(row.CostEur));
            csv.WriteField(FormatDecimal(row.CostLocal));
            csv.WriteField(FormatDateTimeOffset(row.ExchangeRateUpdatedAt));
            csv.WriteField(row.ExternalUrl);
            csv.WriteField(row.Notes);

            await csv.NextRecordAsync();
        }

        await writer.FlushAsync(cancellationToken);

        return stream.ToArray();
    }

    private static string? FormatDate(DateOnly? value)
    {
        return value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string? FormatDateTimeOffset(DateTimeOffset? value)
    {
        return value?.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);
    }

    private static string? FormatDecimal(decimal? value)
    {
        return value?.ToString("G29", CultureInfo.InvariantCulture);
    }
}
