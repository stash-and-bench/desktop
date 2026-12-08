using CsvHelper;

namespace StashAndBench.Application.Import;

public static class ScalematesImportErrorReport
{
    public static async Task<byte[]> CreateAsync(
        string fileName,
        bool validationOnly,
        ScalematesImportResult result,
        CancellationToken cancellationToken = default)
    {
        await using var stream = new MemoryStream();
        await using var csv = CsvWriter.Create(stream, new CsvWriterOptions { WriteByteOrderMark = true }, leaveOpen: true);
        string[] headers = ["File", "Operation", "Outcome", "Rows read", "Imported", "Already imported",
            "Missing links skipped", "Invalid", "Lookups created", "CSV row (0 = file)", "Kind", "Reason"];
        foreach (var header in headers) csv.WriteField(header);
        await csv.EndRecordAsync(cancellationToken);
        foreach (var error in result.Errors)
        {
            cancellationToken.ThrowIfCancellationRequested();
            csv.WriteField(fileName);
            csv.WriteField(validationOnly ? "Validation" : "Import");
            csv.WriteField(result.Outcome.ToString());
            csv.WriteField(result.TotalRows);
            csv.WriteField(result.ImportedRows);
            csv.WriteField(result.SkippedExistingRows);
            csv.WriteField(result.SkippedMissingLinkRows);
            csv.WriteField(result.InvalidRows);
            csv.WriteField(result.CreatedLookupRows);
            csv.WriteField(error.RowNumber);
            csv.WriteField(error.Kind.ToString());
            csv.WriteField(error.Message);
            await csv.EndRecordAsync(cancellationToken);
        }
        await csv.FlushAsync(cancellationToken);
        return stream.ToArray();
    }
}
