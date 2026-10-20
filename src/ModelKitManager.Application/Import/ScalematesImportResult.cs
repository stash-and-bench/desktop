namespace ModelKitManager.Application.Import;

public enum ScalematesImportOutcome { Completed, Canceled, Failed }

public enum ScalematesImportErrorKind { Validation, Parsing, Storage, Cancellation, MissingLink }

public sealed record ScalematesImportRowError(
    int RowNumber,
    string Message,
    ScalematesImportErrorKind Kind = ScalematesImportErrorKind.Validation);

public sealed record ScalematesImportOptions(bool IncludeRowsWithoutLinks = false);

public sealed record ScalematesImportProgress(int RowsRead, int ImportedRows, int SkippedRows, int InvalidRows);

public sealed record ScalematesImportResult(
    int TotalRows,
    int ImportedRows,
    int SkippedExistingRows,
    IReadOnlyList<ScalematesImportRowError> Errors)
{
    public ScalematesImportOutcome Outcome { get; init; }
    public int ReadyRows { get; init; }
    public int MissingLinkRows { get; init; }
    public int SkippedMissingLinkRows { get; init; }
    public int CreatedLookupRows { get; init; }
    public Exception? Failure { get; init; }
    public bool HasChanges => ImportedRows > 0 || CreatedLookupRows > 0;
    public int InvalidRows => Errors.Count(error => error.RowNumber > 1
        && error.Kind is ScalematesImportErrorKind.Validation or ScalematesImportErrorKind.Parsing);
}
