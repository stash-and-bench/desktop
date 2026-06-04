namespace ModelKitManager.Application.Import;

public sealed record ScalematesImportRowError(int RowNumber, string Message);

public sealed record ScalematesImportResult(
    int TotalRows,
    int ImportedRows,
    int SkippedExistingRows,
    IReadOnlyList<ScalematesImportRowError> Errors)
{
    public int InvalidRows => Errors.Count;
}
