using ModelKitManager.Application.Results;

namespace ModelKitManager.Application.Workshop;

public sealed class WorkshopSaveResult<TValue>
    where TValue : class
{
    private WorkshopSaveResult(
        TValue? value,
        ValidationResult validation,
        bool isMissing)
    {
        Value = value;
        Validation = validation;
        IsMissing = isMissing;
    }

    public TValue? Value { get; }

    public ValidationResult Validation { get; }

    public bool IsMissing { get; }

    public bool IsSuccess => Value is not null && Validation.IsValid && !IsMissing;

    public static WorkshopSaveResult<TValue> Success(TValue value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return new WorkshopSaveResult<TValue>(value, ValidationResult.Valid, false);
    }

    public static WorkshopSaveResult<TValue> Invalid(ValidationResult validation)
    {
        ArgumentNullException.ThrowIfNull(validation);

        return new WorkshopSaveResult<TValue>(null, validation, false);
    }

    public static WorkshopSaveResult<TValue> Missing()
    {
        return new WorkshopSaveResult<TValue>(null, ValidationResult.Valid, true);
    }
}
