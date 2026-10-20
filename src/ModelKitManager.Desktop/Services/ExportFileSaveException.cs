namespace ModelKitManager.Desktop.Services;

/// <summary>A local save failed before the atomic commit; the destination was left unchanged.</summary>
public sealed class ExportFileSaveException(string location, Exception innerException)
    : IOException("The export could not be saved. The destination was left unchanged.", innerException)
{
    public string Location { get; } = location;
}
