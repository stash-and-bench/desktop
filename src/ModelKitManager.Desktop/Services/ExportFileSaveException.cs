namespace ModelKitManager.Desktop.Services;

/// <summary>A local save failed before the atomic commit; the destination was left unchanged.</summary>
public sealed class ExportFileSaveException
    : IOException
{
    public ExportFileSaveException(
        string location,
        Exception innerException)
        : base("The export could not be saved. The destination was left unchanged.", innerException)
    {
        Location = location;
    }

    public string Location { get; }
}
