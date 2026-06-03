namespace ModelKitManager.Desktop.Services;

public enum ExportFileKind
{
    Excel,
    Csv
}

public sealed record ExportFileSaveResult(bool Saved, string? Location)
{
    public static ExportFileSaveResult Canceled { get; } = new(false, null);

    public static ExportFileSaveResult Success(string location)
    {
        return new ExportFileSaveResult(true, location);
    }
}

public interface IExportFileSaveService
{
    Task<ExportFileSaveResult> SaveAsync(
        byte[] contents,
        string suggestedFileName,
        ExportFileKind fileKind,
        CancellationToken cancellationToken);
}
