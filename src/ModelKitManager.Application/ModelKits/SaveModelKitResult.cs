using ModelKitManager.Application.Results;

namespace ModelKitManager.Application.ModelKits;

public sealed record SaveModelKitResult
{
    public bool Succeeded { get; init; }

    public bool NotFound { get; init; }

    public ModelKitDetailsDto? ModelKit { get; init; }

    public ValidationResult Validation { get; init; } = ValidationResult.Valid;

    public static SaveModelKitResult Success(ModelKitDetailsDto modelKit)
    {
        return new SaveModelKitResult
        {
            Succeeded = true,
            ModelKit = modelKit
        };
    }

    public static SaveModelKitResult Invalid(ValidationResult validation)
    {
        return new SaveModelKitResult
        {
            Validation = validation
        };
    }

    public static SaveModelKitResult Missing()
    {
        return new SaveModelKitResult
        {
            NotFound = true
        };
    }
}
