using ModelKitManager.Application.Results;

namespace ModelKitManager.Application.Lookups;

public sealed record SaveLookupResult(
    bool Succeeded,
    bool NotFound,
    LookupValueDto? Lookup,
    ValidationResult Validation)
{
    public static SaveLookupResult Success(LookupValueDto lookup)
    {
        return new SaveLookupResult(true, false, lookup, ValidationResult.Valid);
    }

    public static SaveLookupResult Missing()
    {
        return new SaveLookupResult(false, true, null, ValidationResult.Valid);
    }

    public static SaveLookupResult Invalid(ValidationResult validation)
    {
        return new SaveLookupResult(false, false, null, validation);
    }
}
