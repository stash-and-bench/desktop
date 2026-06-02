namespace ModelKitManager.Application.ModelKits;

public sealed record DeleteModelKitResult
{
    public bool Succeeded { get; init; }

    public bool NotFound { get; init; }

    public bool MarkedAsTrashed { get; init; }

    public static DeleteModelKitResult Success()
    {
        return new DeleteModelKitResult
        {
            Succeeded = true,
            MarkedAsTrashed = true
        };
    }

    public static DeleteModelKitResult Missing()
    {
        return new DeleteModelKitResult
        {
            NotFound = true
        };
    }
}
