namespace ModelKitManager.Application.Results;

public sealed class ValidationResult
{
    public static ValidationResult Valid { get; } = new(Array.Empty<ValidationError>());

    public ValidationResult(IEnumerable<ValidationError> errors)
    {
        Errors = errors.ToArray();
    }

    public IReadOnlyList<ValidationError> Errors { get; }

    public bool IsValid => Errors.Count == 0;

    public static ValidationResult FromErrors(IEnumerable<ValidationError> errors)
    {
        return new ValidationResult(errors);
    }
}
