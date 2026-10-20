namespace ModelKitManager.Desktop.Services;

public enum ExportFileKind
{
    Excel,
    Csv
}

public enum ExportFileSaveOutcome
{
    Saved,
    Canceled,
    UnsupportedDestination
}

public enum ExportSaveStage
{
    SelectingDestination,
    Writing,
    Flushing,
    Committing
}

public sealed record ExportSaveProgress(ExportSaveStage Stage, long BytesWritten = 0, long TotalBytes = 0);

public sealed record ExportFileSaveResult(ExportFileSaveOutcome Outcome, string? Location)
{
    public bool Saved => Outcome == ExportFileSaveOutcome.Saved;

    public static ExportFileSaveResult Canceled { get; } = new(ExportFileSaveOutcome.Canceled, null);

    public static ExportFileSaveResult Success(string location)
    {
        return new ExportFileSaveResult(ExportFileSaveOutcome.Saved, location);
    }

    public static ExportFileSaveResult Unsupported(string location) =>
        new(ExportFileSaveOutcome.UnsupportedDestination, location);
}

public interface IExportFileSaveService
{
    Task<ExportFileSaveResult> SaveAsync(
        byte[] contents,
        string suggestedFileName,
        ExportFileKind fileKind,
        IProgress<ExportSaveProgress>? progress,
        CancellationToken cancellationToken);
}
