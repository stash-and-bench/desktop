namespace ModelKitManager.Application.Lookups;

public sealed record LookupItemDto(int Id, string Name, bool IsActive)
{
    public string DisplayName => IsActive ? Name : $"{Name} (inactive)";
}
