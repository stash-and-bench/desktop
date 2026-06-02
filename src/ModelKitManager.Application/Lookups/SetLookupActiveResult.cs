namespace ModelKitManager.Application.Lookups;

public sealed record SetLookupActiveResult(
    bool Succeeded,
    bool NotFound,
    LookupValueDto? Lookup)
{
    public static SetLookupActiveResult Success(LookupValueDto lookup)
    {
        return new SetLookupActiveResult(true, false, lookup);
    }

    public static SetLookupActiveResult Missing()
    {
        return new SetLookupActiveResult(false, true, null);
    }
}
